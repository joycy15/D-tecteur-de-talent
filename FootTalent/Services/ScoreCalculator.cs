using FootTalent.Models;

namespace FootTalent.Services;

/// <summary>
/// Calcul du score (règle du cahier des charges) :
///   score = moyenne des notes des 5 derniers matchs × 10.
/// NOTE : le calcul « officiel » appartient au membre 4. Ici c'est la même règle, en lecture
/// seule, pour que ton espace joueur fonctionne. À la fusion : utilise celle du membre 4 (ou la sienne
/// utilise celle-ci) — l'important est qu'il n'y ait QU'UNE seule règle.
/// </summary>
public static class ScoreCalculator
{
    public static double? CurrentScore(IReadOnlyList<double> ratingsChrono)
    {
        if (ratingsChrono.Count == 0) return null;
        return Math.Round(ratingsChrono.TakeLast(5).Average() * 10, 1);
    }

    /// <summary>Score après chaque match (pour la courbe d'évolution).</summary>
    public static List<ScorePoint> History(IReadOnlyList<PlayerMatchStat> statsChrono)
    {
        var ratings = statsChrono.Select(s => s.Rating).ToList();
        var result = new List<ScorePoint>();
        for (int i = 0; i < ratings.Count; i++)
        {
            int start = Math.Max(0, i - 4);
            var window = ratings.GetRange(start, i - start + 1);
            var score = Math.Round(window.Average() * 10, 1);
            result.Add(new ScorePoint(i + 1, statsChrono[i].Match.Date, statsChrono[i].Match.Opponent, ratings[i], score));
        }
        return result;
    }

    /// <summary>En hausse si les 3 derniers matchs sont meilleurs que les précédents (parmi les 5 derniers).</summary>
    public static Trend GetTrend(IReadOnlyList<double> ratingsChrono)
    {
        if (ratingsChrono.Count < 4) return Trend.NotEnough;
        var last5 = ratingsChrono.TakeLast(5).ToList();
        var recent = last5.TakeLast(3).Average();
        var earlier = last5.Take(last5.Count - 3).Average();
        return recent > earlier ? Trend.Up : Trend.Down;
    }

    /// <summary>Tranches d'âge utilisées pour « Mon niveau ».</summary>
    public static (int Min, int Max, string Label) AgeBracket(int age) => age switch
    {
        <= 14 => (0, 14, "de moins de 15 ans"),
        <= 16 => (15, 16, "de moins de 17 ans"),
        <= 18 => (17, 18, "de moins de 19 ans"),
        <= 20 => (19, 20, "de moins de 21 ans"),
        _ => (21, 200, "de 21 ans et plus"),
    };
}
