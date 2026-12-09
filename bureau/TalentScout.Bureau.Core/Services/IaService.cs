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
        _http = http ?? CreerClient();
        // La bibliothèque du groupe ne sert plus qu'aux réponses de secours (pas de second appel réseau).
        _bibliotheque = new GeminiTalentAiService(_http, new GeminiAiOptions { ApiKey = "", Model = config.GeminiModele });
    }

    public bool Active => !string.IsNullOrWhiteSpace(_config.GeminiCle);

    /// <summary>Dernier problème rencontré avec Gemini (clé refusée, quota, pas d'internet…), affiché à l'utilisateur.</summary>
    public string? DernierProbleme { get; private set; }

    public const string SansCle = "L'IA en ligne n'est pas activée : aucune clé Gemini. Va dans « Paramètres » (menu de gauche), " +
        "colle une clé gratuite créée sur https://aistudio.google.com/apikey puis clique sur « Tester la clé ». " +
        "En attendant, la réponse ci-dessous est calculée par des règles simples.";

    /// <summary>Envoie une consigne à Gemini ; null si pas de clé ou en cas d'erreur (on bascule alors sur le repli).</summary>
    private Task<string?> DemanderAsync(string consigne) => DemanderAsync(null, [("user", consigne)]);

    /// <summary>Attente maximale de la réponse (ou, en streaming, entre deux morceaux) avant d'abandonner.</summary>
    public static TimeSpan DelaiReponse { get; set; } = TimeSpan.FromSeconds(40);

    /// <summary>Niveaux de réflexion essayés dans l'ordre. « minimal » d'abord : avec « low », les modèles Flash récents
    /// réfléchissent parfois des dizaines de milliers de jetons sur une question simple, et la réponse n'arrive jamais à temps.
    /// Si un modèle refuse un niveau (erreur 400), on passe au suivant, puis sans réglage.</summary>
    private static readonly string?[] NiveauxReflexion = ["minimal", "low", null];
    private readonly Dictionary<string, int> _niveauReflexion = new();
    private string? Reflexion(string modele) => NiveauxReflexion[_niveauReflexion.GetValueOrDefault(modele)];

    /// <summary>Appel multi-tours : consigne système + historique (rôles « user » / « model »).
    /// Si <paramref name="morceau"/> est donné, la réponse arrive en continu (streaming) et chaque morceau lui est passé.</summary>
    public async Task<string?> DemanderAsync(string? systeme, IReadOnlyList<(string Role, string Texte)> tours, bool json = false,
        Action<string>? morceau = null, CancellationToken annulation = default)
    {
        if (!Active) { DernierProbleme = SansCle; return null; }
        var essais = new List<string> { _modeleTrouve ?? _config.GeminiModele, "gemini-flash-latest" };
        var reessaiFait = false;
        for (var i = 0; i < essais.Count && i < 6; i++)
        {
            var modele = essais[i];
            var (code, texte, brut) = await AppelerAsync(modele, systeme, tours, json, Reflexion(modele), morceau, annulation);
            if (texte is not null) { DernierProbleme = null; _modeleTrouve = modele; return texte; }
            switch (code)
            {
                case 400 when brut.Contains("thinking", StringComparison.OrdinalIgnoreCase) && _niveauReflexion.GetValueOrDefault(modele) < NiveauxReflexion.Length - 1:
                    _niveauReflexion[modele] = _niveauReflexion.GetValueOrDefault(modele) + 1; i--; continue; // niveau refusé : on essaie le suivant
                case 404:
                    DernierProbleme = $"Le modèle « {modele} » n'existe pas (ou plus) et aucun autre modèle n'a été trouvé pour ta clé.";
                    if (await ChercherModeleAsync() is { } autre && !essais.Contains(autre)) essais.Add(autre);
                    continue;
                case 429 or 500 or 502 or 503 or 504 or 0 when !reessaiFait:
                    reessaiFait = true;                                       // surcharge ou lenteur : on passe à un modèle plus léger
                    if (code != 0) await Task.Delay(800, annulation);         // (flash-lite), sinon un seul nouvel essai
                    if (await ChercherModeleAsync(leger: true) is { } leger && !essais.Contains(leger)) essais.Insert(i + 1, leger);
                    else i--;
                    continue;
            }
            DernierProbleme = code <= 0 ? DernierProbleme : Expliquer(code, brut);
            return null;
        }
        return null;
    }

    /// <summary>Journal technique de l'IA (modèle, durée, code HTTP, message exact de Google) : %LOCALAPPDATA%\TalentScout\ia.log.
    /// La clé n'y est jamais écrite.</summary>
    public static string FichierJournal { get; set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TalentScout", "ia.log");

    public static void Noter(string ligne)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FichierJournal)!);
            if (File.Exists(FichierJournal) && new FileInfo(FichierJournal).Length > 1_000_000) File.Delete(FichierJournal);
            File.AppendAllText(FichierJournal, $"[{DateTime.Now:dd/MM/yyyy HH:mm:ss}] {Regex.Replace(ligne, @"\s+", " ")}\n");
        }
        catch { /* le journal ne doit jamais bloquer l'IA */ }
    }

    /// <summary>Client HTTP : connexion limitée à 15 s, IPv4 essayé avant IPv6 (un IPv6 mal configuré
    /// fait sinon « tourner » l'appli alors que le navigateur marche), proxy du système utilisé.</summary>
    private static HttpClient CreerClient() => new(new SocketsHttpHandler
    {
        ConnectTimeout = TimeSpan.FromSeconds(15),
        PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        DefaultProxyCredentials = System.Net.CredentialCache.DefaultCredentials,
        ConnectCallback = async (ctx, ct) =>
        {
            var adresses = await System.Net.Dns.GetHostAddressesAsync(ctx.DnsEndPoint.Host, ct);
            Exception? erreur = null;
            foreach (var ip in adresses.OrderBy(a => a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork ? 0 : 1))
            {
                var socket = new System.Net.Sockets.Socket(ip.AddressFamily, System.Net.Sockets.SocketType.Stream, System.Net.Sockets.ProtocolType.Tcp) { NoDelay = true };
                try
                {
                    using var essai = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    essai.CancelAfter(TimeSpan.FromSeconds(6));
                    await socket.ConnectAsync(new System.Net.IPEndPoint(ip, ctx.DnsEndPoint.Port), essai.Token);
                    return new System.Net.Sockets.NetworkStream(socket, ownsSocket: true);
                }
                catch (Exception ex)
                {
                    socket.Dispose();
                    erreur = ex;
                    Noter($"Connexion à {ctx.DnsEndPoint.Host} par {ip} impossible : {ex.GetType().Name} {ex.Message}");
                    if (ct.IsCancellationRequested) throw;
                }
            }
            throw new HttpRequestException($"Impossible de se connecter à {ctx.DnsEndPoint.Host} ({adresses.Length} adresse(s) essayée(s)).", erreur);
        },
    }) { Timeout = Timeout.InfiniteTimeSpan }; // délais gérés par appel

    /// <summary>Un appel HTTP. Renvoie (code HTTP ou 0 si délai dépassé / -1 si réseau, texte ou null, corps brut).</summary>
    private async Task<(int Code, string? Texte, string Brut)> AppelerAsync(string modele, string? systeme, IReadOnlyList<(string Role, string Texte)> tours,
        bool json, string? reflexion, Action<string>? morceau, CancellationToken annulation)
    {
        using var delai = CancellationTokenSource.CreateLinkedTokenSource(annulation);
        delai.CancelAfter(DelaiReponse);
        var chrono = System.Diagnostics.Stopwatch.StartNew();
        var action = morceau is null ? "generateContent" : "streamGenerateContent?alt=sse";
        var etape = "connexion / attente de la réponse";
        string Trace() => $"Gemini {modele} ({action}, réflexion {reflexion ?? "par défaut"}) après {chrono.ElapsedMilliseconds} ms, étape « {etape} »";
        try
        {
            using var requete = new HttpRequestMessage(HttpMethod.Post, $"https://generativelanguage.googleapis.com/v1beta/models/{modele}:{action}");
            requete.Headers.Add("x-goog-api-key", _config.GeminiCle);
            // maxOutputTokens compte aussi la réflexion : trop bas, la réponse peut être vide.
            var reglages = new Dictionary<string, object> { ["temperature"] = json ? 0.1 : 0.7, ["maxOutputTokens"] = json ? 2048 : 4096 };
            if (json) reglages["responseMimeType"] = "application/json";
            if (reflexion is not null) reglages["thinkingConfig"] = new Dictionary<string, object> { ["thinkingLevel"] = reflexion };
            var corps = new Dictionary<string, object>
            {
                ["contents"] = tours.Select(t => new { role = t.Role, parts = new[] { new { text = t.Texte } } }).ToArray(),
                ["generationConfig"] = reglages,
            };
            if (systeme is not null) corps["systemInstruction"] = new { parts = new[] { new { text = systeme } } };
            requete.Content = JsonContent.Create(corps);

            using var reponse = await _http.SendAsync(requete, HttpCompletionOption.ResponseHeadersRead, delai.Token);
            if (!reponse.IsSuccessStatusCode)
            {
                var erreur = await reponse.Content.ReadAsStringAsync(delai.Token);
                Noter($"{Trace()} : HTTP {(int)reponse.StatusCode} {reponse.ReasonPhrase} : {(erreur.Length > 600 ? erreur[..600] : erreur)}");
                return ((int)reponse.StatusCode, null, erreur);
            }

            if (morceau is null)
            {
                etape = "lecture de la réponse";
                var brut = await reponse.Content.ReadAsStringAsync(delai.Token);
                var texte = TexteDe(brut);
                if (string.IsNullOrWhiteSpace(texte))
                {
                    DernierProbleme = "Gemini a renvoyé une réponse vide.";
                    Noter($"{Trace()} : réponse vide : {(brut.Length > 600 ? brut[..600] : brut)}");
                    return (0, null, brut);
                }
                Noter($"{Trace()} : OK");
                return (200, texte.Trim(), brut);
            }

            // Streaming : lignes « data: {json} » ; on affiche chaque morceau dès qu'il arrive.
            // Le délai repart à chaque ligne reçue : une longue réponse n'est plus coupée, seul un silence trop long l'est.
            var tout = new StringBuilder();
            var dernier = "";
            etape = "réception du flux (0 morceau)";
            using var flux = await reponse.Content.ReadAsStreamAsync(delai.Token);
            using var lecteur = new StreamReader(flux);
            var n = 0;
            while (await lecteur.ReadLineAsync(delai.Token) is { } ligne)
            {
                delai.CancelAfter(DelaiReponse);
                if (!ligne.StartsWith("data:")) continue;
                dernier = ligne;
                var bout = TexteDe(ligne[5..].Trim());
                etape = $"réception du flux ({++n} morceau(x))";
                if (string.IsNullOrEmpty(bout)) continue;
                tout.Append(bout);
                morceau(bout);
            }
            if (tout.Length == 0)
            {
                DernierProbleme = "Gemini a renvoyé une réponse vide.";
                Noter($"{Trace()} : réponse vide, dernier morceau : {(dernier.Length > 600 ? dernier[..600] : dernier)}");
                return (0, null, "");
            }
            Noter($"{Trace()} : OK");
            return (200, tout.ToString().Trim(), "");
        }
        catch (OperationCanceledException ex) when (!annulation.IsCancellationRequested)
        {
            Noter($"{Trace()} : délai dépassé ({DelaiReponse.TotalSeconds:0} s sans réponse) : {ex.GetType().Name} {ex.InnerException?.Message}");
            DernierProbleme = $"Gemini n'a pas répondu à temps (modèle {modele}, {chrono.Elapsed.TotalSeconds:0} s, étape : {etape}).";
            return (0, null, "");
        }
        catch (HttpRequestException ex)
        {
            Noter($"{Trace()} : erreur réseau : {ex}");
            DernierProbleme = "Pas d'accès à Google depuis l'appli (pare-feu, antivirus ou proxy ?) : " + (ex.InnerException?.Message ?? ex.Message);
            return (-1, null, "");
        }
        catch (JsonException ex)
        {
            Noter($"{Trace()} : réponse illisible : {ex.Message}");
            DernierProbleme = "Réponse de Gemini illisible : " + ex.Message;
            return (-1, null, "");
        }
    }

    /// <summary>Texte d'une réponse Gemini, sans les « pensées » internes du modèle.</summary>
    private static string TexteDe(string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("candidates", out var c) || c.GetArrayLength() == 0) return "";
        if (!c[0].TryGetProperty("content", out var contenu) || !contenu.TryGetProperty("parts", out var parts)) return "";
        return string.Concat(parts.EnumerateArray()
            .Where(p => !(p.TryGetProperty("thought", out var t) && t.ValueKind == JsonValueKind.True))
            .Select(p => p.TryGetProperty("text", out var t) ? t.GetString() : ""));
    }

    /// <summary>Modèle qui a marché la dernière fois (gardé pour toute la session).</summary>
    private string? _modeleTrouve;

    public string ModeleUtilise => _modeleTrouve ?? _config.GeminiModele;

    /// <summary>Liste les modèles de la clé (API ListModels) et choisit le meilleur « flash » stable qui sait générer du texte.</summary>
    private async Task<string?> ChercherModeleAsync(bool leger = false)
    {
        try
        {
            using var delai = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            using var requete = new HttpRequestMessage(HttpMethod.Get, "https://generativelanguage.googleapis.com/v1beta/models?pageSize=200");
            requete.Headers.Add("x-goog-api-key", _config.GeminiCle);
            using var reponse = await _http.SendAsync(requete, delai.Token);
            if (!reponse.IsSuccessStatusCode) { Noter($"Liste des modèles : HTTP {(int)reponse.StatusCode}"); return null; }
            using var doc = JsonDocument.Parse(await reponse.Content.ReadAsStringAsync());
            var noms = doc.RootElement.GetProperty("models").EnumerateArray()
                .Where(m => m.TryGetProperty("supportedGenerationMethods", out var g) && g.EnumerateArray().Any(x => x.GetString() == "generateContent"))
                .Select(m => m.GetProperty("name").GetString()!.Replace("models/", ""))
                .ToList();
            if (leger && noms.Where(n => n.Contains("flash-lite") && !Regex.IsMatch(n, "image|tts|audio|live|preview|exp")).ToList() is { Count: > 0 } lites)
                return ChoisirModele(lites);
            return ChoisirModele(noms);
        }
        catch (Exception ex) { Noter($"Liste des modèles impossible : {ex.GetType().Name} {ex.Message}"); return null; }
    }

    /// <summary>Préférence : « flash » texte, stable (sans preview/exp), non « lite », puis la version la plus récente.</summary>
    public static string? ChoisirModele(IEnumerable<string> noms)
    {
        static bool Special(string n) => Regex.IsMatch(n, "image|tts|audio|live|embedding|vision|robotics|computer|native");
        var candidats = noms.Where(n => n.Contains("flash") && !Special(n)).ToList();
        if (candidats.Count == 0) candidats = noms.Where(n => n.StartsWith("gemini") && !Special(n)).ToList();
        return candidats
            .OrderBy(n => Regex.IsMatch(n, "preview|exp") ? 1 : 0)
            .ThenBy(n => n.Contains("lite") ? 1 : 0)
            .ThenByDescending(n => n.EndsWith("latest") ? 1 : 0)
            .ThenByDescending(n => Regex.Match(n, @"\d+(\.\d+)?").Success ? double.Parse(Regex.Match(n, @"\d+(\.\d+)?").Value, System.Globalization.CultureInfo.InvariantCulture) : 0)
            .FirstOrDefault();
    }

    private static string Expliquer(int code, string brut) => code switch
    {
        400 when brut.Contains("API_KEY_INVALID") || brut.Contains("API key not valid") => "La clé Gemini est invalide : vérifie-la dans « Paramètres ».",
        400 when brut.Contains("location is not supported") || brut.Contains("FAILED_PRECONDITION") => "Gemini n'est pas disponible depuis ton pays/compte.",
        401 or 403 => "La clé Gemini est refusée (clé invalide ou API non activée) : vérifie-la dans « Paramètres ».",
        429 => "Quota Gemini atteint (trop de demandes) : réessaie dans une minute.",
        >= 500 => "Le service Gemini a un souci temporaire : réessaie plus tard.",
        _ => $"Gemini a répondu une erreur {code} : " + (brut.Length > 200 ? brut[..200] : brut),
    };

    /// <summary>Petit appel pour vérifier la clé depuis l'écran « Paramètres ».</summary>
    public async Task<(bool Ok, string Message)> TesterAsync()
    {
        var chrono = System.Diagnostics.Stopwatch.StartNew();
        var r = await DemanderAsync(null, [("user", "Réponds juste : OK")]);
        return r is not null
            ? (true, $"La clé fonctionne : l'IA en ligne est activée (modèle {ModeleUtilise}, réponse en {chrono.Elapsed.TotalSeconds:0.0} s).")
            : (false, (DernierProbleme ?? "Échec inconnu.") + $"\nDétails techniques : {FichierJournal}");
    }

    /// <summary>Note ajoutée sous une réponse de secours pour expliquer pourquoi l'IA en ligne n'a pas répondu.</summary>
    public string NoteRepli => "(Réponse de secours calculée par l'application. " + (DernierProbleme ?? SansCle) +
        (Active ? $" Détails techniques : {FichierJournal}" : "") + ")";

    private const string Cadre = "Tu es l'assistant de éclosion, une application de détection de talents au football. " +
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
        var texte = await DemanderAsync(Cadre + "Rédige une fiche résumé de recrutement pour ce joueur : points forts, points à surveiller, " +
            "ce qu'il faut vérifier lors d'un essai, et une prévision prudente. Court, en listes.\n" + Donnees(j, Classements.Calculer(j)));
        if (texte is not null) return new(texte, false);
        var r = await _bibliotheque.GeneratePlayerSummaryAsync(Contexte(j));
        static string Liste(IEnumerable<string> l) => string.Join("\n", l.Select(x => "• " + x));
        var physique = DerniersTests(j).OrderByDescending(t => t.Note).ToList();
        var tests = physique.Count == 0 ? "" : $"\n\nTests physiques : meilleur critère {physique[0].Critere.Libelle} ({physique[0].Note:0}/100), " +
                                               $"plus faible {physique[^1].Critere.Libelle} ({physique[^1].Note:0}/100).";
        return new($"Points forts :\n{Liste(r.Strengths)}\n\nPoints à surveiller :\n{Liste(r.Weaknesses)}\n\n" +
                   $"À vérifier lors d'un essai :\n{Liste(r.TrialChecks)}\n\nPrévision : {r.NextMatchesForecast}{tests}", true);
    }

    public async Task<ReponseIa> ComparerAsync(Joueur a, Joueur b)
    {
        var texte = await DemanderAsync(Cadre + "Compare ces deux joueurs pour un staff ou un recruteur : 3 à 5 différences clés " +
            "(matchs, tests physiques, régularité), le profil de chacun, puis une conclusion prudente (qui choisir et pour quel besoin).\n\n" +
            "JOUEUR A\n" + Donnees(a, Classements.Calculer(a)) + "\nJOUEUR B\n" + Donnees(b, Classements.Calculer(b)));
        if (texte is not null) return new(texte, false);
        var r = await _bibliotheque.ComparePlayersAsync([Contexte(a), Contexte(b)]);
        return new($"{r.Synthesis}\n\n" + string.Join("\n", r.KeyDifferences.Select(d => "• " + d)), true);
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
        const string consigne = """
            Tu convertis une recherche de recruteur de football en filtres. Réponds UNIQUEMENT par un objet JSON :
            {"poste": "Gardien" | "Défenseur" | "Milieu" | "Attaquant" | null, "ageMin": entier | null, "ageMax": entier | null,
             "scoreMin": nombre entre 0 et 100 | null, "explication": "phrase courte en français"}
            Règles : latéral, central, arrière = Défenseur ; ailier, avant-centre, buteur, numéro 9 = Attaquant ;
            sentinelle, meneur, relayeur, numéro 10 = Milieu ; goal = Gardien.
            « moins de 20 ans » → ageMax 19 ; « U19 » → ageMax 18 ; « jeune » ou « espoir » → ageMax 19 ;
            « bon », « prometteur », « talentueux » → scoreMin 65 ; « très bon », « excellent », « meilleur » → scoreMin 75.
            Exemple : « un attaquant rapide de moins de 18 ans prometteur » → {"poste":"Attaquant","ageMin":null,"ageMax":17,"scoreMin":65,"explication":"Attaquant, 17 ans maximum, score ≥ 65."}
            """;
        var texte = await DemanderAsync(consigne, [("user", demande)], json: true);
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
            _ when Regex.IsMatch(d, "d[ée]fen|lat[ée]ral|central|arri[èe]re|stoppeur") => "Défenseur",
            _ when Regex.IsMatch(d, "milieu|meneur|relayeur|sentinelle|num[ée]ro 10|\\b10\\b") => "Milieu",
            _ when Regex.IsMatch(d, "attaqu|avant|buteur|ailier|striker|num[ée]ro 9|\\b9\\b") => "Attaquant",
            _ => null,
        };
        int? ageMin = null, ageMax = null;
        if (Regex.Match(d, @"moins de (\d{1,2}) ans") is { Success: true } m1) ageMax = int.Parse(m1.Groups[1].Value) - 1;
        if (Regex.Match(d, @"(\d{1,2}) ans (?:max|maximum|au plus)") is { Success: true } m2) ageMax = int.Parse(m2.Groups[1].Value);
        if (Regex.Match(d, @"plus de (\d{1,2}) ans") is { Success: true } m3) ageMin = int.Parse(m3.Groups[1].Value) + 1;
        if (Regex.Match(d, @"entre (\d{1,2}) et (\d{1,2}) ans") is { Success: true } m4) { ageMin = int.Parse(m4.Groups[1].Value); ageMax = int.Parse(m4.Groups[2].Value); }
        if (Regex.Match(d, @"\bu(\d{2})\b") is { Success: true } m5) ageMax = int.Parse(m5.Groups[1].Value) - 1;
        if (Regex.Match(d, @"(?:<|-) ?(\d{2}) ?ans") is { Success: true } m7) ageMax = int.Parse(m7.Groups[1].Value) - 1;
        if (ageMin is null && ageMax is null && Regex.Match(d, @"\b(\d{2}) ans\b") is { Success: true } m8) ageMin = ageMax = int.Parse(m8.Groups[1].Value);
        if (ageMax is null && Regex.IsMatch(d, "jeune|espoir|p[ée]pite")) ageMax = 19;
        double? scoreMin = Regex.Match(d, @"score (?:de |d'au moins |minimum |sup[ée]rieur [àa] |> ?)?(\d{2})") is { Success: true } m6 ? double.Parse(m6.Groups[1].Value) : null;
        if (scoreMin is null && Regex.IsMatch(d, "excellent|meilleur|tr[èe]s bon|top")) scoreMin = 75;
        if (scoreMin is null && Regex.IsMatch(d, "talent|prometteur|\\bbon\\b|fort")) scoreMin = 65;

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
