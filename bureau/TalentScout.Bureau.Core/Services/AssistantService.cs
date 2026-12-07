using System.Text;
using System.Text.RegularExpressions;
using Match = TalentScout.Bureau.Core.Models.Match;
using TalentScout.Bureau.Core.Models;

namespace TalentScout.Bureau.Core.Services;

/// <summary>Un message de la conversation avec l'assistant.</summary>
public sealed record MessageIa(bool DeLUtilisateur, string Texte, bool Repli = false);

/// <summary>
/// Assistant IA football conversationnel, pour chaque rôle. Il répond à partir des données de l'utilisateur connecté
/// (sa fiche pour un joueur, son effectif et ses matchs pour un club, la base pour un recruteur ou l'admin).
/// Sans clé Gemini, des règles donnent une réponse utile (conseils, composition 4-3-3, analyse du dernier match, recherche).
/// </summary>
public sealed class AssistantService(IaService ia, JoueurService joueurs, MatchService matchs, ClassementService classement)
{
    public const string Systeme = """
        Tu es « éclosion IA », un assistant conversationnel polyvalent, comme Gemini : tu peux discuter de tout et de rien
        (salutations, culture générale, études, conseils, explications, humour léger…), en français, de façon naturelle et chaleureuse.
        Tu es intégré à éclosion, une application de gestion de club et de détection de talents au football : tu es donc aussi
        un expert du football (entraînement, tactique, préparation physique, mental, recrutement).
        Règles :
        - Adapte la longueur : une ou deux phrases pour une salutation ou une question simple, des listes courtes pour un conseil.
        - Quand la question porte sur l'utilisateur, ses joueurs, ses matchs ou la base, appuie-toi sur les DONNÉES ci-dessous
          et cite les chiffres utiles. N'invente jamais de statistiques ; si une donnée manque, dis-le.
        - Joueur : méthodes de travail précises (exercices, fréquence, durée) selon son poste, son âge et ses points faibles.
        - Coach / club : compositions (système, rôle de chaque joueur nommé), analyse de match, gestion de la forme.
        - Recruteur : profils à suivre parmi les joueurs fournis, comparaisons, points à vérifier lors d'un essai.
        - Pas de diagnostic médical : renvoie vers un professionnel en cas de blessure.
        """;

    /// <summary>Phrases d'exemple proposées selon le rôle.</summary>
    public static IReadOnlyList<string> Suggestions(Role role) => role switch
    {
        Role.Joueur => ["Quelles méthodes de travail adopter pour m'améliorer ?", "Quels sont mes points forts et mes points faibles ?", "Comment progresser en vitesse ?"],
        Role.Club => ["Propose-moi une composition en 4-3-3 avec mon effectif", "Analyse notre dernier match", "Quels joueurs sont en forme en ce moment ?"],
        Role.Recruteur => ["Trouve-moi un attaquant de moins de 20 ans avec un bon score", "Quels sont les 5 meilleurs talents de la base ?", "Que vérifier lors d'un essai ?"],
        _ => ["Quels sont les meilleurs talents de la base ?", "Résume l'activité des clubs", "Quels joueurs progressent le plus ?"],
    };

    // ----- Contexte : données compactes de l'utilisateur -----

    public async Task<string> ContexteAsync(Utilisateur moi)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Utilisateur : {moi.Nom}, rôle {moi.Role}{(moi.Club is not null ? ", club " + moi.Club.Nom : "")}. Date : {DateTime.Today:dd/MM/yyyy}.");
        if (moi.Role == Role.Joueur && moi.JoueurId is int id && await joueurs.ChargerAsync(id) is { } j)
        {
            sb.AppendLine("SA FICHE :").Append(IaService.Donnees(j, Classements.Calculer(j)));
            var pos = await classement.PositionAsync(id);
            sb.AppendLine($"Rang : {pos.RangClub}/{pos.TailleClub} dans son club, {pos.RangBase}/{pos.TailleBase} dans la base, {pos.RangPairs}/{pos.TaillePairs} parmi les {pos.LibellePairs}.");
        }
        else if (moi.Role == Role.Club && moi.ClubId is int club)
        {
            var effectif = await classement.ClassementAsync(moi, new FiltreClassement(ClubId: club));
            sb.AppendLine("EFFECTIF (nom, poste, âge, score talent /100, note moy. /10, buts, tendance) :");
            foreach (var l in effectif) sb.AppendLine($"- {l.Nom}, {l.Poste}, {l.Age} ans, {l.TalentTexte}, {l.NoteTexte}, {l.Score.Buts} b, {l.TendanceTexte}");
            sb.AppendLine("DERNIERS MATCHS :");
            foreach (var m in (await matchs.ListeAsync(new FiltreMatchs(ClubId: club))).Take(5))
                sb.AppendLine($"- {m.Date:dd/MM/yyyy} {m.Competition} : {m.ClubDomicile?.Nom} {m.Score} {m.ClubExterieur?.Nom}");
            if (await DernierMatchAsync(club) is { } dernier) sb.Append(ResumeMatch(dernier));
        }
        else
        {
            var base_ = await classement.ClassementAsync(moi, new FiltreClassement(SeulementVisibles: moi.Role != Role.Admin));
            sb.AppendLine("MEILLEURS JOUEURS DE LA BASE (nom, poste, âge, club, score talent, note moy., tendance) :");
            foreach (var l in base_.Take(12)) sb.AppendLine($"- {l.Nom}, {l.Poste}, {l.Age} ans, {l.Club}, {l.TalentTexte}, {l.NoteTexte}, {l.TendanceTexte}");
        }
        return sb.ToString();
    }

    private async Task<Match?> DernierMatchAsync(int clubId)
    {
        var dernier = (await matchs.ListeAsync(new FiltreMatchs(ClubId: clubId, Etat: EtatMatch.Termine))).FirstOrDefault();
        return dernier is null ? null : await matchs.ChargerAsync(dernier.Id);
    }

    private static string ResumeMatch(Match m)
    {
        var sb = new StringBuilder($"DÉTAIL DU DERNIER MATCH ({m.Date:dd/MM/yyyy}, {m.ClubDomicile?.Nom} {m.Score} {m.ClubExterieur?.Nom}) :\n");
        foreach (var p in m.Participations.OrderByDescending(p => p.Note))
            sb.AppendLine($"- {p.Joueur?.NomComplet} : {p.Minutes} min, note {p.Note}, {p.Buts} b, {p.PassesDecisives} pd, {p.CartonsJaunes} j, {p.CartonsRouges} r");
        foreach (var l in MatchService.Comparer(m)) sb.AppendLine($"  {l.Statistique} : {l.Domicile:0.#} - {l.Exterieur:0.#}");
        return sb.ToString();
    }

    // ----- Conversation -----

    /// <summary>Contexte gardé 3 minutes par utilisateur : pas de recalcul (et de requêtes) à chaque message.</summary>
    private readonly Dictionary<int, (DateTime Le, string Texte)> _cache = new();

    private async Task<string> ContexteRapideAsync(Utilisateur moi)
    {
        if (_cache.TryGetValue(moi.Id, out var c) && DateTime.UtcNow - c.Le < TimeSpan.FromMinutes(3)) return c.Texte;
        var texte = await ContexteAsync(moi);
        _cache[moi.Id] = (DateTime.UtcNow, texte);
        return texte;
    }

    /// <param name="morceau">Reçoit la réponse au fur et à mesure (affichage en direct).</param>
    public async Task<ReponseIa> RepondreAsync(Utilisateur moi, IReadOnlyList<MessageIa> historique, string question, Action<string>? morceau = null)
    {
        var contexte = ia.Active ? await ContexteRapideAsync(moi) : "";
        var tours = Tours(historique, question);
        var texte = await ia.DemanderAsync(Systeme + "\nDONNÉES DE L'UTILISATEUR :\n" + contexte, tours, morceau: morceau);
        if (texte is not null) return new(texte, false);
        return new(await RepliAsync(moi, question) + "\n\n" + ia.NoteRepli, true);
    }

    /// <summary>Historique pour Gemini : 8 derniers messages, sans les réponses de secours,
    /// commence par l'utilisateur et alterne utilisateur / IA (deux messages de suite du même côté sont fusionnés).</summary>
    public static List<(string Role, string Texte)> Tours(IReadOnlyList<MessageIa> historique, string question)
    {
        var tours = new List<(string Role, string Texte)>();
        foreach (var m in historique.Where(m => !m.Repli).TakeLast(8).Append(new MessageIa(true, question)))
        {
            var role = m.DeLUtilisateur ? "user" : "model";
            if (tours.Count == 0 && role == "model") continue;
            if (tours.Count > 0 && tours[^1].Role == role) tours[^1] = (role, tours[^1].Texte + "\n" + m.Texte);
            else tours.Add((role, m.Texte));
        }
        return tours;
    }

    /// <summary>Réponses par règles, selon les mots de la question et le rôle.</summary>
    public async Task<string> RepliAsync(Utilisateur moi, string question)
    {
        var q = question.ToLowerInvariant();
        bool A(string motif) => Regex.IsMatch(q, motif);

        if (Regex.IsMatch(q.Trim(), @"^(bonjour|bonsoir|salut|hel+o+|hi|hey|coucou|yo|cc|[çc]a va|merci|ok)\b") && q.Length < 40)
            return (A("merci") ? "Avec plaisir ! " : A("[çc]a va") ? "Ça va très bien, merci ! " : $"Salut {moi.Nom.Split(' ')[0]} ! ") +
                   "Je suis l'assistant football d'éclosion. Tu peux par exemple me demander : " + string.Join(" · ", Suggestions(moi.Role)) + ".";

        if (A("compo|composition|disposition|formation|4-3-3|4-4-2|3-5-2|aligner|titulaire|onze|placer|tactique") && moi.ClubId is int c)
            return Composition(await classement.ClassementAsync(moi, new FiltreClassement(ClubId: c)));

        if (A("dernier match|analyse|analyser|bilan du match|match") && moi.ClubId is int c2 && await DernierMatchAsync(c2) is { } m)
            return AnalyseMatch(m, c2);

        if (moi.Role == Role.Joueur && moi.JoueurId is int id && await joueurs.ChargerAsync(id) is { } j)
            return "Voici mes conseils d'après tes résultats :\n" + IaService.ConseilsRepli(j, Classements.Calculer(j));

        if (A("cherche|trouve|recherche|meilleur|talent|attaquant|milieu|défenseur|defenseur|gardien|ans"))
        {
            var critere = IaService.RechercheRepli(question);
            var lignes = (await classement.ClassementAsync(moi, new FiltreClassement(Poste: critere.Poste, AgeMin: critere.AgeMin, AgeMax: critere.AgeMax, SeulementVisibles: moi.Role != Role.Admin)))
                .Where(l => critere.ScoreMin is null || l.Talent >= critere.ScoreMin).Take(5).ToList();
            return lignes.Count == 0 ? "Aucun joueur ne correspond. " + critere.Explication
                : critere.Explication + "\n" + string.Join("\n", lignes.Select(l => $"• {l.Nom} ({l.Poste}, {l.Age} ans, {l.Club}) : score {l.TalentTexte}/100, {l.TendanceTexte}"));
        }

        if (A("forme|progress|hausse") && moi.ClubId is int c3)
        {
            var eff = await classement.ClassementAsync(moi, new FiltreClassement(ClubId: c3));
            var hausse = eff.Where(l => l.Score.Tendance == Tendance.Hausse).Select(l => l.Nom).ToList();
            return IaService.ResumeEffectifRepli(eff) + (hausse.Count > 0 ? "" : "\n• Personne n'est en nette progression pour l'instant.");
        }

        if (A("essai|vérifier|verifier"))
            return "À vérifier lors d'un essai :\n• le niveau dans un vrai match (pas seulement à l'entraînement)\n• la vitesse de prise de décision\n" +
                   "• le comportement après une erreur\n• la condition physique sur 90 minutes\n• les deux pieds et le jeu dos au but selon le poste";

        return "Sans l'IA en ligne, je ne sais répondre qu'aux questions sur tes données foot. Essaie par exemple : " + string.Join(" · ", Suggestions(moi.Role)) + ".";
    }

    /// <summary>4-3-3 : meilleur gardien, 4 défenseurs, 3 milieux, 3 attaquants (par score talent).</summary>
    public static string Composition(IReadOnlyList<LigneClassement> effectif)
    {
        if (effectif.Count == 0) return "Ton effectif est vide : ajoute des joueurs pour que je propose une composition.";
        var pris = new HashSet<int>();
        List<LigneClassement> Choisir(string poste, int n)
        {
            var l = effectif.Where(x => x.Poste == poste && !pris.Contains(x.JoueurId)).OrderByDescending(x => x.Talent ?? 0).Take(n).ToList();
            foreach (var x in l) pris.Add(x.JoueurId);
            return l;
        }
        var lignes = new (string Libelle, List<LigneClassement> J, int N)[]
            { ("Gardien", Choisir("Gardien", 1), 1), ("Défense (4)", Choisir("Défenseur", 4), 4), ("Milieu (3)", Choisir("Milieu", 3), 3), ("Attaque (3)", Choisir("Attaquant", 3), 3) };
        var sb = new StringBuilder("Proposition en 4-3-3 (les meilleurs scores à chaque poste) :\n");
        foreach (var (lib, j, n) in lignes)
            sb.AppendLine($"• {lib} : " + (j.Count == 0 ? "personne à ce poste" : string.Join(", ", j.Select(x => $"{x.Nom} ({x.TalentTexte})"))) + (j.Count < n ? $"  ⚠ il manque {n - j.Count} joueur(s)" : ""));
        var remplacants = effectif.Where(x => !pris.Contains(x.JoueurId)).OrderByDescending(x => x.Talent ?? 0).Take(5).ToList();
        if (remplacants.Count > 0) sb.AppendLine("• Remplaçants : " + string.Join(", ", remplacants.Select(x => $"{x.Nom} ({x.Poste})")));
        sb.Append("Si l'attaque est plus fournie que le milieu, un 4-4-2 peut mieux convenir.");
        return sb.ToString();
    }

    public static string AnalyseMatch(Match m, int monClub)
    {
        var nous = m.ClubDomicileId == monClub;
        var (pour, contre) = nous ? (m.ButsDomicile, m.ButsExterieur) : (m.ButsExterieur, m.ButsDomicile);
        var sb = new StringBuilder($"Dernier match ({m.Date:dd/MM/yyyy}) : {m.ClubDomicile?.Nom} {m.Score} {m.ClubExterieur?.Nom} → " +
            (pour > contre ? "victoire" : pour == contre ? "match nul" : "défaite") + ".\n");
        var miens = m.Participations.Where(p => p.ClubId == monClub).ToList();
        if (miens.Count == 0) return sb.Append("La feuille de match n'est pas remplie : ajoute les joueurs et leurs notes pour une analyse détaillée.").ToString();
        var top = miens.OrderByDescending(p => p.Note).First();
        var bas = miens.OrderBy(p => p.Note).First();
        sb.AppendLine($"• Meilleur joueur : {top.Joueur?.NomComplet} (note {top.Note}).");
        if (bas != top) sb.AppendLine($"• Plus en difficulté : {bas.Joueur?.NomComplet} (note {bas.Note}) : à revoir en vidéo avec lui.");
        var cartons = miens.Sum(p => p.CartonsJaunes + p.CartonsRouges);
        if (cartons > 0) sb.AppendLine($"• {cartons} carton(s) : attention à la discipline.");
        sb.AppendLine($"• Note moyenne de l'équipe : {miens.Average(p => p.Note):0.0}/10.");
        sb.Append(pour < contre ? "• Piste : travailler la récupération haute et les transitions défensives à l'entraînement."
                                : "• Piste : garder la même base et faire tourner ceux qui ont peu joué.");
        return sb.ToString();
    }
}
