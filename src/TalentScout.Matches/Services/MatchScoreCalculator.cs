using TalentScout.Matches.Contracts;

namespace TalentScout.Matches.Services;

/// <summary>Deterministic 0-100 score from match performance, consistency and results.</summary>
public sealed class MatchScoreCalculator
{
    public double Calculate(IEnumerable<PlayerMatch> matches)
    {
        ArgumentNullException.ThrowIfNull(matches);
        var played = matches.Where(match => match.MinutesPlayed > 0).ToArray();
        if (played.Length == 0) return 0;

        // Normalize component averages before weighting; disciplinary deductions apply per match.
        var rating = played.Average(match => match.RatingOutOfTen) * 10;
        var contribution = Math.Min(100, played.Average(match => match.Goals * 18 + match.Assists * 12
            + match.KeyPasses * 2.5 + match.TacklesWon * 1.5 + match.Interceptions));
        var minutes = played.Average(match => Math.Min(1, match.MinutesPlayed / 90d)) * 100;
        var results = played.Average(match => match.Result switch
        {
            MatchResult.Win => 100,
            MatchResult.Draw => 60,
            _ => 25
        });
        var discipline = played.Average(match => Math.Max(0, 100 - match.YellowCards * 8 - match.RedCards * 25));

        return Math.Round(Math.Clamp(rating * .45 + contribution * .20 + minutes * .10
            + results * .15 + discipline * .10, 0, 100), 1, MidpointRounding.AwayFromZero);
    }
}
