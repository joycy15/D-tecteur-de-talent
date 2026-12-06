namespace TalentScout.Matches.Contracts;

public enum MatchResult
{
    Win,
    Draw,
    Loss
}

/// <summary>A player's contribution in one match. Goals and assists are player statistics, not team score.</summary>
public sealed record PlayerMatch(
    Guid Id,
    Guid PlayerId,
    DateOnly Date,
    string Opponent,
    string Competition,
    bool WasHome,
    int TeamGoals,
    int OpponentGoals,
    int MinutesPlayed,
    int Goals,
    int Assists,
    int KeyPasses,
    int TacklesWon,
    int Interceptions,
    int YellowCards,
    int RedCards,
    double RatingOutOfTen,
    string? Notes = null)
{
    public MatchResult Result => TeamGoals > OpponentGoals
        ? MatchResult.Win
        : TeamGoals == OpponentGoals ? MatchResult.Draw : MatchResult.Loss;
}

public sealed record MatchSearchFilter(
    Guid? PlayerId = null,
    DateOnly? From = null,
    DateOnly? To = null,
    string? Opponent = null,
    MatchResult? Result = null,
    int? MinimumGoals = null,
    int? MinimumRating = null,
    string? Competition = null);

public sealed record PlayerMatchScore(
    Guid PlayerId,
    int MatchCount,
    double AverageRating,
    double ScoreOutOfHundred,
    int Goals,
    int Assists,
    int Wins,
    int Draws,
    int Losses);

public sealed record RankedPlayer(
    Guid PlayerId,
    string PlayerName,
    double ScoreOutOfHundred,
    int MatchCount,
    double AverageRating,
    int Goals,
    int Assists,
    int Rank);

public sealed class MatchValidationException(string message) : ArgumentException(message);
