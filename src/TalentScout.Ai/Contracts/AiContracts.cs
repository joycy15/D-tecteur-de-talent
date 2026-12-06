namespace TalentScout.Ai.Contracts;

public sealed record PlayerMatchSnapshot(
    DateOnly Date,
    string Opponent,
    int Minutes,
    int Goals,
    int Assists,
    double RatingOutOfTen);

public sealed record PlayerAiContext(
    string Name,
    int Age,
    string Position,
    string PreferredFoot,
    string Club,
    double ScoreOutOfHundred,
    bool IsTrendingUp,
    IReadOnlyList<PlayerMatchSnapshot> RecentMatches);

public sealed record PlayerSummaryReport(
    IReadOnlyList<string> Strengths,
    IReadOnlyList<string> Weaknesses,
    IReadOnlyList<string> TrialChecks,
    string NextMatchesForecast,
    bool IsFallback);

public sealed record PlayerComparisonReport(
    IReadOnlyList<string> PlayerNames,
    string Synthesis,
    IReadOnlyList<string> KeyDifferences,
    bool IsFallback);
