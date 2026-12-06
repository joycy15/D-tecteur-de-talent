using TalentScout.Ai.Contracts;
using TalentScout.Ai.Services;
using Xunit;

namespace TalentScout.Ai.Tests;

public sealed class TalentAiServiceTests
{
    private static PlayerAiContext SamplePlayer(bool trendingUp = true, double score = 78.0)
    {
        var matches = new List<PlayerMatchSnapshot>
        {
            new(new DateOnly(2026, 11, 10), "Canon Yaounde", 90, 1, 1, 8.0),
            new(new DateOnly(2026, 11, 17), "Coton Sport", 85, 0, 1, 7.5),
            new(new DateOnly(2026, 11, 24), "Dynamo Douala", 90, 1, 0, 8.0)
        };

        return new PlayerAiContext(
            Name: "Jean Mbarga",
            Age: 18,
            Position: "Milieu offensif",
            PreferredFoot: "Gauche",
            Club: "Academie Tsinga",
            ScoreOutOfHundred: score,
            IsTrendingUp: trendingUp,
            RecentMatches: matches);
    }

    [Fact]
    public async Task GeneratePlayerSummaryAsync_WithoutApiKey_UsesTrendFallback()
    {
        using var http = new HttpClient();
        var service = new GeminiTalentAiService(http, new GeminiAiOptions { ApiKey = "" });

        var report = await service.GeneratePlayerSummaryAsync(SamplePlayer(trendingUp: true, score: 78.3));

        Assert.True(report.IsFallback);
        Assert.NotEmpty(report.Strengths);
        Assert.NotEmpty(report.Weaknesses);
        Assert.NotEmpty(report.TrialChecks);
        Assert.Contains("en hausse", report.NextMatchesForecast, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GeneratePlayerSummaryAsync_TrendingDown_ReflectsDownwardTrendInFallback()
    {
        using var http = new HttpClient();
        var service = new GeminiTalentAiService(http, new GeminiAiOptions { ApiKey = "" });

        var report = await service.GeneratePlayerSummaryAsync(SamplePlayer(trendingUp: false, score: 62.0));

        Assert.True(report.IsFallback);
        Assert.Contains("en baisse", report.NextMatchesForecast, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ComparePlayersAsync_WithTwoOrThreePlayers_ReturnsComparisonFallback()
    {
        using var http = new HttpClient();
        var service = new GeminiTalentAiService(http, new GeminiAiOptions { ApiKey = "" });

        var p1 = SamplePlayer(trendingUp: true, score: 82.0);
        var p2 = p1 with { Name = "Paul Nkoulou", ScoreOutOfHundred = 71.0, IsTrendingUp = false };
        var p3 = p1 with { Name = "Cedric Essomba", ScoreOutOfHundred = 76.5, IsTrendingUp = true };

        var comparison = await service.ComparePlayersAsync([p1, p2, p3]);

        Assert.True(comparison.IsFallback);
        Assert.Equal(3, comparison.PlayerNames.Count);
        Assert.Contains("Jean Mbarga", comparison.Synthesis);
        Assert.Equal(3, comparison.KeyDifferences.Count);
    }

    [Fact]
    public async Task ComparePlayersAsync_WithLessThanTwoPlayers_ThrowsArgumentException()
    {
        using var http = new HttpClient();
        var service = new GeminiTalentAiService(http, new GeminiAiOptions { ApiKey = "" });

        await Assert.ThrowsAsync<ArgumentException>(() => service.ComparePlayersAsync([SamplePlayer()]));
    }
}