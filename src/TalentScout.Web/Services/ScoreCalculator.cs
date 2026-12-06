using TalentScout.Matches.Contracts;
using TalentScout.Matches.Services;
using TalentScout.Web.Models;

namespace TalentScout.Web.Services;

public enum Tendance { PasAssezDeMatchs, Hausse, Baisse }

/// <summary>
/// Règle de score : formule du membre 4 (MatchScoreCalculator).
/// C'est la seule règle de calcul de l'application : toutes les pages passent par ici.
/// </summary>
public static class ScoreCalculator
{
    private static readonly MatchScoreCalculator Calculateur = new();

    /// <summary>Convertit une performance en <see cref="PlayerMatch"/> (la bibliothèque du membre 4).</summary>
    public static PlayerMatch VersPlayerMatch(PerformanceMatch p) => new(
        Id(p.Id), Id(p.JoueurId), p.Match!.Date, p.Match.Adversaire, p.Match.Competition,
        p.Match.Domicile, p.Match.ButsEquipe, p.Match.ButsAdversaire, p.Minutes, p.Buts, p.PassesDecisives,
        p.PassesCles, p.TaclesGagnes, p.Interceptions, p.CartonsJaunes, p.CartonsRouges, p.Note);

    private static Guid Id(int id) => new(id, 0, 0, new byte[8]);

    /// <summary>Score sur 100 (formule du membre 4 : notes, contribution, temps de jeu, résultats, discipline), ou null sans match.</summary>
    public static double? Score(IEnumerable<PerformanceMatch> performances)
    {
        var matchs = performances.Select(VersPlayerMatch).ToList();
        return matchs.Count == 0 ? null : Calculateur.Calculate(matchs);
    }

    /// <summary>En hausse si les 3 derniers matchs sont meilleurs que les précédents (parmi les 5 derniers).</summary>
    public static Tendance TendanceDe(IReadOnlyList<double> notesChrono)
    {
        if (notesChrono.Count < 4) return Tendance.PasAssezDeMatchs;
        var cinq = notesChrono.TakeLast(5).ToList();
        var recent = cinq.TakeLast(3).Average();
        var avant = cinq.Take(cinq.Count - 3).Average();
        return recent > avant ? Tendance.Hausse : Tendance.Baisse;
    }

    public static int Age(DateOnly naissance, DateOnly aujourdhui)
    {
        var age = aujourdhui.Year - naissance.Year;
        if (naissance > aujourdhui.AddYears(-age)) age--;
        return age;
    }

    /// <summary>Tranche d'âge utilisée pour comparer un joueur à ses pairs.</summary>
    public static (int Min, int Max, string Libelle) TrancheAge(int age) => age switch
    {
        <= 14 => (0, 14, "de moins de 15 ans"),
        <= 16 => (15, 16, "de moins de 17 ans"),
        <= 18 => (17, 18, "de moins de 19 ans"),
        <= 20 => (19, 20, "de moins de 21 ans"),
        _ => (21, 200, "de 21 ans et plus"),
    };
}
