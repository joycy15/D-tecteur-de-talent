using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using TalentScout.Ai.Contracts;
using TalentScout.Ai.Services;
using TalentScout.Bureau.Core.Models;

namespace TalentScout.Bureau.Core.Services;

/// <summary>Réponse de l'IA. Repli = calculée par des règles simples (pas de clé ou API injoignable).</summary>
public sealed record ReponseIa(string Texte, bool Repli);

/// <summary>Critères extraits d'une recherche en langage naturel.</summary>
public sealed record RechercheIa(string? Poste, int? AgeMin, int? AgeMax, double? ScoreMin, string Explication, bool Repli);

/// <summary>
/// L'IA aide chaque rôle à décider, elle ne décide pas à sa place.
/// Joueur : conseils et potentiel. Club : résumé de l'effectif, comparaison commentée.
/// Recruteur : recherche en langage naturel, fiche résumé. Admin : aide à la modération.
/// Sans clé Gemini (ou si l'API ne répond pas), chaque fonction donne une réponse de secours calculée par des règles.
/// </summary>
public sealed class IaService
{
    private readonly HttpClient _http;
    private readonly Configuration _config;
    private readonly GeminiTalentAiService _bibliotheque;

    public IaService(Configuration config, HttpClient? http = null)
    {
        _config = config;
        _http = http ?? new HttpClient { Timeout = TimeSpan.FromSeconds(25) };
        _bibliotheque = new GeminiTalentAiService(_http, new GeminiAiOptions { ApiKey = config.GeminiCle, Model = config.GeminiModele });
    }

    public bool Active => !string.IsNullOrWhiteSpace(_config.GeminiCle);

    /// <summary>Envoie une consigne à Gemini ; null si pas de clé ou en cas d'erreur (on bascule alors sur le repli).</summary>
    private async Task<string?> DemanderAsync(string consigne)
    {
        if (!Active) return null;
        try
        {
            using var requete = new HttpRequestMessage(HttpMethod.Post,
                $"https://generativelanguage.googleapis.com/v1beta/models/{_config.GeminiModele}:generateContent");
            requete.Headers.Add("x-goog-api-key", _config.GeminiCle);
            requete.Content = JsonContent.Create(new { contents = new[] { new { parts = new[] { new { text = consigne } } } } });
            using var reponse = await _http.SendAsync(requete);
            if (!reponse.IsSuccessStatusCode) return null;
            using var doc = JsonDocument.Parse(await reponse.Content.ReadAsStringAsync());
            var texte = doc.RootElement.GetProperty("candidates")[0].GetProperty("content").GetProperty("parts")[0].GetProperty("text").GetString();
            return string.IsNullOrWhiteSpace(texte) ? null : texte.Trim();
        }
        catch (Exception) { return null; }
    }

    private const string Cadre = "Tu es l'assistant de TalentScout, une application de détection de talents au football. " +
        "Réponds en français, simplement, sans inventer de données. Tu aides la décision, tu ne la prends pas.\n\n";

    public static string Donnees(Joueur j, ScoreJoueur s)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Joueur : {j.NomComplet}, {j.Age} ans, {j.Poste}, pied {j.PiedFort}, club {j.Club?.Nom ?? "aucun"}.");
        sb.AppendLine($"Score talent {s.Talent?.ToString("0.0") ?? "?"}/100 (matchs {s.Matchs?.ToString("0.0") ?? "?"}, tests physiques {s.Tests?.ToString("0.0") ?? "?"}).");
        sb.AppendLine($"{s.NbMatchs} matchs, {s.Buts} buts, {s.Passes} passes décisives, note moyenne {s.NoteMoyenne?.ToString("0.0") ?? "?"}/10, tendance {s.Tendance}.");
        foreach (var p in j.Participations.Where(p => p.Match is not null).OrderByDescending(p => p.Match!.Date).Take(5))
            sb.AppendLine($"- {p.Match!.Date:dd/MM/yyyy} : {p.Minutes} min, {p.Buts} but(s), {p.PassesDecisives} passe(s) D., {p.CartonsJaunes} jaune(s), note {p.Note}");
        foreach (var t in DerniersTests(j))
            sb.AppendLine($"- Test {t.Critere.Libelle} : {t.Valeur} {t.Critere.Unite} (note {t.Note}/100)");
        return sb.ToString();
    }

    private static List<(CritereTest Critere, double Valeur, double Note)> DerniersTests(Joueur j) =>
        j.Tests.GroupBy(t => t.Type).Select(g => g.OrderBy(t => t.Date).Last())
            .Select(t => (CriteresTests.De(t.Type), t.Valeur, CriteresTests.De(t.Type).Note(t.Valeur))).ToList();

    // ----- Joueur : conseils et potentiel -----

    public async Task<ReponseIa> ConseilsJoueurAsync(Joueur j)
    {
        var s = Classements.Calculer(j);
        var texte = await DemanderAsync(Cadre + "Donne à ce jeune joueur 4 conseils concrets pour progresser (entraînement, physique, jeu) " +
            "puis une phrase sur son potentiel, en t'appuyant uniquement sur ces données :\n" + Donnees(j, s));
        return texte is not null ? new(texte, false) : new(ConseilsRepli(j, s), true);
    }

    public static string ConseilsRepli(Joueur j, ScoreJoueur s)
    {
        var lignes = new List<string>();
        var tests = DerniersTests(j).OrderBy(t => t.Note).ToList();
        foreach (var t in tests.Take(2))
            lignes.Add($"• Travaille ton point faible « {t.Critere.Libelle} » ({t.Valeur} {t.Critere.Unite}, {t.Note:0}/100) : " + t.Critere.Type switch
            {
                TypeTest.Vitesse30m => "sprints courts de 10 à 30 m, départs arrêtés.",
                TypeTest.Endurance => "footing fractionné et intervalles 30/30.",
                TypeTest.Detente => "pliométrie : sauts, montées de genoux, gainage.",
                TypeTest.Frappe => "frappes répétées des deux pieds après les séances.",
                TypeTest.Passes => "jeux de passes en une touche et conservation.",
                _ => "parcours de conduite de balle entre plots, tête levée.",
            });
        if (tests.Count > 0) lignes.Add($"• Ton point fort : « {tests[^1].Critere.Libelle} » ({tests[^1].Note:0}/100). Mets-le en avant.");
        if (j.Participations.Sum(p => p.CartonsJaunes + p.CartonsRouges) >= 2) lignes.Add("• Attention à la discipline : tes cartons font baisser ton score.");
        lignes.Add(s.Tendance switch
        {
            Tendance.Hausse => "• Tes derniers matchs sont meilleurs : continue sur cette lancée.",
            Tendance.Baisse => "• Tes derniers matchs sont moins bons : parles-en avec ton coach pour comprendre pourquoi.",
            _ => "• Joue plus de matchs pour que ta tendance soit calculée.",
        });
        var potentiel = s.Talent switch
        {
            >= 75 => "Potentiel élevé : ton profil peut attirer les recruteurs.",
            >= 60 => "Bon potentiel : quelques progrès ciblés peuvent faire la différence.",
            null => "Pas encore assez de données pour estimer ton potentiel.",
            _ => "Potentiel à développer : la régularité sera la clé.",
        };
        return string.Join("\n", lignes) + "\n\n" + potentiel;
    }

    // ----- Recruteur : fiche résumé ; Club : comparaison commentée (bibliothèque IA du groupe) -----

    public static PlayerAiContext Contexte(Joueur j)
    {
        var s = Classements.Calculer(j);
        return new PlayerAiContext(j.NomComplet, j.Age, j.Poste, j.PiedFort, j.Club?.Nom ?? "Sans club", s.Talent ?? 0,
            s.Tendance == Tendance.Hausse,
            j.Participations.Where(p => p.Match is not null).OrderByDescending(p => p.Match!.Date).Take(5)
                .Select(p => new PlayerMatchSnapshot(p.Match!.Date, p.Match.Affiche, p.Minutes, p.Buts, p.PassesDecisives, p.Note)).ToList());
    }

    public async Task<ReponseIa> FicheResumeAsync(Joueur j)
    {
        var r = await _bibliotheque.GeneratePlayerSummaryAsync(Contexte(j));
        static string Liste(IEnumerable<string> l) => string.Join("\n", l.Select(x => "• " + x));
        var physique = DerniersTests(j).OrderByDescending(t => t.Note).ToList();
        var tests = physique.Count == 0 ? "" : $"\n\nTests physiques : meilleur critère {physique[0].Critere.Libelle} ({physique[0].Note:0}/100), " +
                                               $"plus faible {physique[^1].Critere.Libelle} ({physique[^1].Note:0}/100).";
        return new($"Points forts :\n{Liste(r.Strengths)}\n\nPoints à surveiller :\n{Liste(r.Weaknesses)}\n\n" +
                   $"À vérifier lors d'un essai :\n{Liste(r.TrialChecks)}\n\nPrévision : {r.NextMatchesForecast}{tests}", r.IsFallback);
    }

    public async Task<ReponseIa> ComparerAsync(Joueur a, Joueur b)
    {
        var r = await _bibliotheque.ComparePlayersAsync([Contexte(a), Contexte(b)]);
        return new($"{r.Synthesis}\n\n" + string.Join("\n", r.KeyDifferences.Select(d => "• " + d)), r.IsFallback);
    }

    // ----- Club : résumé de l'effectif -----

    public async Task<ReponseIa> ResumeEffectifAsync(string club, IReadOnlyList<LigneClassement> effectif)
    {
        var donnees = string.Join("\n", effectif.Select(l =>
            $"- {l.Nom}, {l.Poste}, {l.Age} ans : score {l.TalentTexte}, matchs {l.MatchsTexte}, tests {l.TestsTexte}, {l.Score.Buts} buts, tendance {l.Score.Tendance}"));
        var texte = await DemanderAsync(Cadre + $"Fais un résumé court de l'effectif du club {club} pour son staff : " +
            "les joueurs en forme, ceux à accompagner, et les postes à renforcer. Données :\n" + donnees);
        return texte is not null ? new(texte, false) : new(ResumeEffectifRepli(effectif), true);
    }

    public static string ResumeEffectifRepli(IReadOnlyList<LigneClassement> effectif)
    {
        if (effectif.Count == 0) return "Aucun joueur dans l'effectif.";
        var notes = effectif.Where(l => l.Talent is not null).OrderByDescending(l => l.Talent).ToList();
        var sb = new StringBuilder();
        if (notes.Count > 0) sb.AppendLine($"• Meilleur score : {notes[0].Nom} ({notes[0].TalentTexte}/100).");
        var hausse = effectif.Where(l => l.Score.Tendance == Tendance.Hausse).Select(l => l.Nom).ToList();
        if (hausse.Count > 0) sb.AppendLine($"• En progression : {string.Join(", ", hausse)}.");
        var baisse = effectif.Where(l => l.Score.Tendance == Tendance.Baisse).Select(l => l.Nom).ToList();
        if (baisse.Count > 0) sb.AppendLine($"• À accompagner (forme en baisse) : {string.Join(", ", baisse)}.");
        var postes = effectif.GroupBy(l => l.Poste).Select(g => (Poste: g.Key, Moyenne: g.Average(l => l.Talent ?? 0))).OrderBy(x => x.Moyenne).First();
        sb.AppendLine($"• Poste le plus faible en moyenne : {postes.Poste} ({postes.Moyenne:0.0}/100).");
        var manquants = JoueurService.Postes.Except(effectif.Select(l => l.Poste)).ToList();
        if (manquants.Count > 0) sb.AppendLine($"• Aucun joueur au poste : {string.Join(", ", manquants)}.");
        return sb.ToString().TrimEnd();
    }

    // ----- Recruteur : recherche en langage naturel -----

    public async Task<RechercheIa> RechercheNaturelleAsync(string demande)
    {
        var texte = await DemanderAsync(Cadre + "Transforme cette recherche de recruteur en critères. Réponds UNIQUEMENT par un objet JSON " +
            "{\"poste\": \"Gardien|Défenseur|Milieu|Attaquant\" ou null, \"ageMin\": nombre ou null, \"ageMax\": nombre ou null, " +
            "\"scoreMin\": nombre sur 100 ou null, \"explication\": \"phrase courte\"}.\nRecherche : " + demande);
        if (texte is not null)
        {
            try
            {
                var json = texte[texte.IndexOf('{')..(texte.LastIndexOf('}') + 1)];
                using var doc = JsonDocument.Parse(json);
                var r = doc.RootElement;
                string? Chaine(string n) => r.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
                double? Nombre(string n) => r.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : null;
                var poste = JoueurService.Postes.FirstOrDefault(p => string.Equals(p, Chaine("poste"), StringComparison.OrdinalIgnoreCase));
                return new(poste, (int?)Nombre("ageMin"), (int?)Nombre("ageMax"), Nombre("scoreMin"), Chaine("explication") ?? "", false);
            }
            catch (Exception) { /* réponse inattendue : on utilise le repli */ }
        }
        return RechercheRepli(demande);
    }

    /// <summary>Repli : repère le poste, l'âge et le score dans la phrase (« attaquant de moins de 18 ans avec un score de 70 »).</summary>
    public static RechercheIa RechercheRepli(string demande)
    {
        var d = demande.ToLowerInvariant();
        string? poste = d switch
        {
            _ when Regex.IsMatch(d, "gardien|goal") => "Gardien",
            _ when Regex.IsMatch(d, "d[ée]fen|lat[ée]ral|central|arri[èe]re") => "Défenseur",
            _ when Regex.IsMatch(d, "milieu|meneur|relayeur") => "Milieu",
            _ when Regex.IsMatch(d, "attaqu|avant|buteur|ailier|striker") => "Attaquant",
            _ => null,
        };
        int? ageMin = null, ageMax = null;
        if (Regex.Match(d, @"moins de (\d{1,2}) ans") is { Success: true } m1) ageMax = int.Parse(m1.Groups[1].Value) - 1;
        if (Regex.Match(d, @"(\d{1,2}) ans (?:max|maximum|au plus)") is { Success: true } m2) ageMax = int.Parse(m2.Groups[1].Value);
        if (Regex.Match(d, @"plus de (\d{1,2}) ans") is { Success: true } m3) ageMin = int.Parse(m3.Groups[1].Value) + 1;
        if (Regex.Match(d, @"entre (\d{1,2}) et (\d{1,2}) ans") is { Success: true } m4) { ageMin = int.Parse(m4.Groups[1].Value); ageMax = int.Parse(m4.Groups[2].Value); }
        if (Regex.Match(d, @"\bu(\d{2})\b") is { Success: true } m5) ageMax = int.Parse(m5.Groups[1].Value) - 1;
        double? scoreMin = Regex.Match(d, @"score (?:de |d'au moins |minimum |sup[ée]rieur [àa] |> ?)?(\d{2})") is { Success: true } m6 ? double.Parse(m6.Groups[1].Value) : null;
        if (scoreMin is null && Regex.IsMatch(d, "talent|prometteur|meilleur|tr[èe]s bon")) scoreMin = 65;

        var morceaux = new List<string>();
        if (poste is not null) morceaux.Add($"poste {poste}");
        if (ageMin is not null) morceaux.Add($"{ageMin} ans minimum");
        if (ageMax is not null) morceaux.Add($"{ageMax} ans maximum");
        if (scoreMin is not null) morceaux.Add($"score talent ≥ {scoreMin}");
        return new(poste, ageMin, ageMax, scoreMin,
            morceaux.Count == 0 ? "Aucun critère reconnu : essaie par exemple « milieu de moins de 19 ans avec un score de 65 »." : "Critères : " + string.Join(", ", morceaux) + ".", true);
    }

    // ----- Admin : aide à la modération -----

    private static readonly string[] MotsSuspects =
        ["argent", "paiement", "payer", "frais", "virement", "western", "mobile money", "carte bancaire", "mot de passe",
         "whatsapp", "urgent", "passeport", "garanti", "100%", "inscription payante", "caution"];

    public async Task<ReponseIa> AnalyseModerationAsync(string message, string expediteur)
    {
        var texte = await DemanderAsync(Cadre + "Un joueur a signalé cette proposition de recrutement. Évalue le risque (faible, moyen, élevé) " +
            "d'arnaque ou d'abus, explique en 3 points, puis conseille l'administrateur (garder ou supprimer). " +
            $"Expéditeur : {expediteur}.\nMessage : « {message} »");
        return texte is not null ? new(texte, false) : new(ModerationRepli(message), true);
    }

    public static string ModerationRepli(string message)
    {
        var m = message.ToLowerInvariant();
        var trouves = MotsSuspects.Where(m.Contains).ToList();
        var risque = trouves.Count switch { 0 => "faible", 1 => "moyen", _ => "élevé" };
        return $"Risque estimé : {risque}.\n" + (trouves.Count == 0
            ? "• Aucun mot typique d'arnaque (argent, frais, virement…) n'a été trouvé.\n• Conseil : garder la proposition si l'expéditeur est un compte validé."
            : $"• Mots sensibles trouvés : {string.Join(", ", trouves)}.\n• Un vrai club ou recruteur ne demande jamais d'argent au joueur.\n" +
              "• Conseil : supprimer la proposition et vérifier le compte de l'expéditeur.");
    }
}
