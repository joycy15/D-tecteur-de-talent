using Microsoft.EntityFrameworkCore;
using TalentScout.Bureau.Core.Data;
using TalentScout.Bureau.Core.Models;
using TalentScout.Matches.Contracts;
using TalentScout.Matches.Services;

namespace TalentScout.Bureau.Core.Services;

public enum Tendance { PasAssezDeMatchs, Hausse, Baisse }

/// <summary>Le détail du score d'un joueur.</summary>
public sealed record ScoreJoueur(double? Talent, double? Matchs, double? Tests, int NbMatchs, int Buts, int Passes, double? NoteMoyenne, Tendance Tendance);

public sealed record LigneClassement(int JoueurId, string Nom, string Club, int? ClubId, string Poste, int Age, bool Visible, ScoreJoueur Score)
{
    public int? Rang { get; init; }
    public double? Talent => Score.Talent;
    public string TalentTexte => Score.Talent?.ToString("0.0") ?? "—";
    public string MatchsTexte => Score.Matchs?.ToString("0.0") ?? "—";
    public string TestsTexte => Score.Tests?.ToString("0.0") ?? "—";
    public string NoteTexte => Score.NoteMoyenne?.ToString("0.0") ?? "—";
    public string TendanceTexte => Score.Tendance switch { Tendance.Hausse => "▲ en hausse", Tendance.Baisse => "▼ en baisse", _ => "—" };
}

public sealed record FiltreClassement(int? ClubId = null, string? Poste = null, int? AgeMin = null, int? AgeMax = null, bool SeulementVisibles = false);

/// <summary>Position d'un joueur : dans son club, dans toute la base, et parmi les joueurs de son poste et de son âge.</summary>
public sealed record Position(int? RangClub, int TailleClub, int? RangBase, int TailleBase, int? RangPairs, int TaillePairs, string LibellePairs);

public sealed record PointCourbe(DateOnly Date, double Valeur);

/// <summary>
/// Score talent sur 100 = 70 % score des matchs (formule du membre 4 : note 45 %, contribution 20 %,
/// minutes 10 %, résultats 15 %, discipline 10 %) + 30 % tests physiques (dernier résultat de chaque critère).
/// Si un des deux blocs manque, l'autre compte pour 100 %.
/// </summary>
public static partial class Classements
{
    public const double PoidsMatchs = 0.7, PoidsTests = 0.3;
    private static readonly MatchScoreCalculator Calculateur = new();

    public static int Age(DateOnly naissance, DateOnly aujourdhui)
    {
        var age = aujourdhui.Year - naissance.Year;
        if (naissance > aujourdhui.AddYears(-age)) age--;
        return age;
    }

    /// <summary>Tranche d'âge des « pairs » d'un joueur.</summary>
    public static (int Min, int Max, string Libelle) TrancheAge(int age) => age switch
    {
        <= 16 => (0, 16, "16 ans et moins"),
        <= 18 => (17, 18, "17-18 ans"),
        <= 20 => (19, 20, "19-20 ans"),
        _ => (21, 200, "21 ans et plus"),
    };

    /// <summary>Convertit une participation pour la bibliothèque de score du membre 4 (score vu du club du joueur).</summary>
    public static PlayerMatch VersPlayerMatch(Participation p)
    {
        var m = p.Match!;
        var domicile = p.ClubId == m.ClubDomicileId;
        return new PlayerMatch(Guid.Empty, Guid.Empty, m.Date, "", m.Competition, domicile,
            domicile ? m.ButsDomicile : m.ButsExterieur, domicile ? m.ButsExterieur : m.ButsDomicile,
            p.Minutes, p.Buts, p.PassesDecisives, p.PassesCles, p.TaclesGagnes, p.Interceptions, p.CartonsJaunes, p.CartonsRouges, p.Note);
    }

    public static double? ScoreMatchs(IEnumerable<Participation> participations)
    {
        var matchs = participations.Where(p => p.Match?.Etat != EtatMatch.Prevu).Select(VersPlayerMatch).ToList();
        return matchs.Count == 0 ? null : Calculateur.Calculate(matchs);
    }

    /// <summary>Moyenne des notes /100 du dernier test de chaque critère.</summary>
    public static double? ScoreTests(IEnumerable<TestPhysique> tests)
    {
        var derniers = tests.GroupBy(t => t.Type).Select(g => g.OrderBy(t => t.Date).ThenBy(t => t.Id).Last()).ToList();
        return derniers.Count == 0 ? null : Math.Round(derniers.Average(t => CriteresTests.De(t.Type).Note(t.Valeur)), 1);
    }

    public static double? Combiner(double? matchs, double? tests) => (matchs, tests) switch
    {
        (null, null) => null,
        ({ } m, null) => m,
        (null, { } t) => t,
        ({ } m, { } t) => Math.Round(m * PoidsMatchs + t * PoidsTests, 1),
    };

    /// <summary>En hausse si la moyenne des 3 derniers matchs dépasse celle des précédents (sur les 5 derniers).</summary>
    public static Tendance TendanceDe(IReadOnlyList<double> notesChrono)
    {
        if (notesChrono.Count < 4) return Tendance.PasAssezDeMatchs;
        var cinq = notesChrono.TakeLast(5).ToList();
        return cinq.TakeLast(3).Average() > cinq.Take(cinq.Count - 3).Average() ? Tendance.Hausse : Tendance.Baisse;
    }

    public static ScoreJoueur Calculer(Joueur j)
    {
        var joues = j.Participations.Where(p => p.Match?.Etat != EtatMatch.Prevu).OrderBy(p => p.Match!.Date).ToList();
        var matchs = ScoreMatchs(joues);
        var tests = ScoreTests(j.Tests);
        return new ScoreJoueur(Combiner(matchs, tests), matchs, tests, joues.Count, joues.Sum(p => p.Buts), joues.Sum(p => p.PassesDecisives),
            joues.Count == 0 ? null : Math.Round(joues.Average(p => p.Note), 2), TendanceDe(joues.Select(p => p.Note).ToList()));
    }

    /// <summary>Classe les lignes par score talent décroissant ; ex aequo = même rang ; sans score = pas de rang.</summary>
    public static List<LigneClassement> Classer(IEnumerable<LigneClassement> lignes)
    {
        var triees = lignes.OrderByDescending(l => l.Talent ?? -1).ThenBy(l => l.Nom).ToList();
        var resultat = new List<LigneClassement>();
        int rang = 0; double? precedent = null;
        for (var i = 0; i < triees.Count; i++)
        {
            var l = triees[i];
            if (l.Talent is null) { resultat.Add(l); continue; }
            if (l.Talent != precedent) rang = i + 1;
            precedent = l.Talent;
            resultat.Add(l with { Rang = rang });
        }
        return resultat;
    }

    // ----- Courbes -----

    public static List<PointCourbe> CourbeNotes(Joueur j) =>
        j.Participations.Where(p => p.Match!.Etat != EtatMatch.Prevu).OrderBy(p => p.Match!.Date)
            .Select(p => new PointCourbe(p.Match!.Date, p.Note)).ToList();

    /// <summary>Score des matchs recalculé après chaque match, sur les 5 derniers (forme du moment).</summary>
    public static List<PointCourbe> CourbeScoreMatchs(Joueur j)
    {
        var joues = j.Participations.Where(p => p.Match!.Etat != EtatMatch.Prevu).OrderBy(p => p.Match!.Date).ToList();
        return joues.Select((p, i) => new PointCourbe(p.Match!.Date, ScoreMatchs(joues.Skip(Math.Max(0, i - 4)).Take(Math.Min(5, i + 1)))!.Value)).ToList();
    }

    public static List<PointCourbe> CourbeTest(Joueur j, TypeTest type) =>
        j.Tests.Where(t => t.Type == type).OrderBy(t => t.Date).Select(t => new PointCourbe(t.Date, t.Valeur)).ToList();
}

public sealed class ClassementService(Func<AppDbContext> db)
{
    private async Task<List<LigneClassement>> ToutesLesLignesAsync()
    {
        await using var ctx = db();
        var joueurs = await ctx.Joueurs.Include(j => j.Club)
            .Include(j => j.Participations).ThenInclude(p => p.Match)
            .Include(j => j.Tests).AsSplitQuery().AsNoTracking().ToListAsync();
        return joueurs.Select(j => new LigneClassement(j.Id, j.NomComplet, j.Club?.Nom ?? "Sans club", j.ClubId, j.Poste, j.Age,
            j.VisibleRecruteurs, Classements.Calculer(j))).ToList();
    }

    /// <summary>Classement filtré. Un recruteur ne voit que les joueurs visibles ; un club voit aussi tout son effectif.</summary>
    public async Task<List<LigneClassement>> ClassementAsync(Utilisateur moi, FiltreClassement f)
    {
        IEnumerable<LigneClassement> lignes = await ToutesLesLignesAsync();
        if (moi.Role != Role.Admin)
            lignes = lignes.Where(l => l.Visible || (moi.ClubId != null && l.ClubId == moi.ClubId) || l.JoueurId == moi.JoueurId);
        if (f.SeulementVisibles) lignes = lignes.Where(l => l.Visible);
        if (f.ClubId is not null) lignes = lignes.Where(l => l.ClubId == f.ClubId);
        if (!string.IsNullOrWhiteSpace(f.Poste)) lignes = lignes.Where(l => l.Poste == f.Poste);
        if (f.AgeMin is not null) lignes = lignes.Where(l => l.Age >= f.AgeMin);
        if (f.AgeMax is not null) lignes = lignes.Where(l => l.Age <= f.AgeMax);
        return Classements.Classer(lignes);
    }

    /// <summary>Rang du joueur dans son club, dans toute la base et parmi ses pairs (même poste, même tranche d'âge).</summary>
    public async Task<Position> PositionAsync(int joueurId)
    {
        var toutes = await ToutesLesLignesAsync();
        var moi = toutes.First(l => l.JoueurId == joueurId);
        var (min, max, libelle) = Classements.TrancheAge(moi.Age);
        int? Rang(IEnumerable<LigneClassement> groupe) => Classements.Classer(groupe).First(l => l.JoueurId == joueurId).Rang;
        var club = toutes.Where(l => l.ClubId == moi.ClubId).ToList();
        var pairs = toutes.Where(l => l.Poste == moi.Poste && l.Age >= min && l.Age <= max).ToList();
        // Joueur libre (sans club) : pas de rang « club ».
        return new Position(moi.ClubId is null ? null : Rang(club), club.Count, Rang(toutes), toutes.Count, Rang(pairs), pairs.Count,
            $"{moi.Poste.ToLower()}s de {libelle}");
    }

    /// <summary>Moyennes de référence (club du joueur et toute la base) pour comparer ses statistiques.</summary>
    public async Task<(ScoreJoueur Club, ScoreJoueur Base)> MoyennesAsync(int? clubId)
    {
        var toutes = await ToutesLesLignesAsync();
        static ScoreJoueur Moyenne(List<LigneClassement> l)
        {
            double? M(Func<ScoreJoueur, double?> f) => l.Select(x => f(x.Score)).Where(v => v is not null).DefaultIfEmpty().Average() is { } v ? Math.Round(v, 1) : null;
            return new ScoreJoueur(M(s => s.Talent), M(s => s.Matchs), M(s => s.Tests), (int)Math.Round(l.Average(x => x.Score.NbMatchs)),
                (int)Math.Round(l.Average(x => x.Score.Buts)), (int)Math.Round(l.Average(x => x.Score.Passes)), M(s => s.NoteMoyenne), Tendance.PasAssezDeMatchs);
        }
        var club = toutes.Where(l => l.ClubId == clubId).ToList();
        return (Moyenne(club.Count > 0 ? club : toutes), Moyenne(toutes));
    }
}
