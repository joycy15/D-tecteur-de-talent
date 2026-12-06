using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using TalentScout.Ai.Contracts;

namespace TalentScout.Ai.Services;

public sealed class GeminiAiOptions
{
    public string ApiKey { get; init; } = string.Empty;
    public string Model { get; init; } = "gemini-2.5-flash";
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(20);
}

public sealed class GeminiTalentAiService : ITalentAiService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _httpClient;
    private readonly GeminiAiOptions _options;
    private readonly TrendFallbackAiService _summaryFallback;
    private readonly PlayerComparisonFallbackService _comparisonFallback;

    public GeminiTalentAiService(
        HttpClient httpClient,
        GeminiAiOptions options,
        TrendFallbackAiService? summaryFallback = null,
        PlayerComparisonFallbackService? comparisonFallback = null)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _summaryFallback = summaryFallback ?? new TrendFallbackAiService();
        _comparisonFallback = comparisonFallback ?? new PlayerComparisonFallbackService();

        if (_httpClient.Timeout == System.Threading.Timeout.InfiniteTimeSpan)
        {
            _httpClient.Timeout = _options.Timeout;
        }
    }

    public async Task<PlayerSummaryReport> GeneratePlayerSummaryAsync(
        PlayerAiContext player,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(player);

        if (string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            return _summaryFallback.BuildSummaryFallback(player);
        }

        try
        {
            var prompt = TalentAiPromptBuilder.BuildSummaryPrompt(player);
            var rawText = await SendPromptAsync(prompt, cancellationToken).ConfigureAwait(false);
            var jsonPayload = ExtractJsonObject(rawText);

            if (string.IsNullOrWhiteSpace(jsonPayload))
            {
                return _summaryFallback.BuildSummaryFallback(player);
            }

            var parsed = JsonSerializer.Deserialize<SummaryAiDto>(jsonPayload, JsonOptions);
            if (parsed is null || string.IsNullOrWhiteSpace(parsed.NextMatchesForecast))
            {
                return _summaryFallback.BuildSummaryFallback(player);
            }

            return new PlayerSummaryReport(
                Strengths: parsed.Strengths is { Count: > 0 } ? parsed.Strengths : _summaryFallback.BuildSummaryFallback(player).Strengths,
                Weaknesses: parsed.Weaknesses is { Count: > 0 } ? parsed.Weaknesses : _summaryFallback.BuildSummaryFallback(player).Weaknesses,
                TrialChecks: parsed.TrialChecks is { Count: > 0 } ? parsed.TrialChecks : _summaryFallback.BuildSummaryFallback(player).TrialChecks,
                NextMatchesForecast: parsed.NextMatchesForecast.Trim(),
                IsFallback: false);
        }
        catch (Exception) when (cancellationToken.IsCancellationRequested is false)
        {
            return _summaryFallback.BuildSummaryFallback(player);
        }
    }

    public async Task<PlayerComparisonReport> ComparePlayersAsync(
        IReadOnlyList<PlayerAiContext> players,
        CancellationToken cancellationToken = default)
    {
        var fallback = _comparisonFallback.BuildComparisonFallback(players);

        if (string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            return fallback;
        }

        try
        {
            var prompt = TalentAiPromptBuilder.BuildComparisonPrompt(players);
            var rawText = await SendPromptAsync(prompt, cancellationToken).ConfigureAwait(false);
            var jsonPayload = ExtractJsonObject(rawText);

            if (string.IsNullOrWhiteSpace(jsonPayload))
            {
                return fallback;
            }

            var parsed = JsonSerializer.Deserialize<ComparisonAiDto>(jsonPayload, JsonOptions);
            if (parsed is null || string.IsNullOrWhiteSpace(parsed.Synthesis))
            {
                return fallback;
            }

            return new PlayerComparisonReport(
                PlayerNames: fallback.PlayerNames,
                Synthesis: parsed.Synthesis.Trim(),
                KeyDifferences: parsed.KeyDifferences is { Count: > 0 } ? parsed.KeyDifferences : fallback.KeyDifferences,
                IsFallback: false);
        }
        catch (Exception) when (cancellationToken.IsCancellationRequested is false)
        {
            return fallback;
        }
    }

    private async Task<string> SendPromptAsync(string prompt, CancellationToken cancellationToken)
    {
        var endpoint = $"https://generativelanguage.googleapis.com/v1beta/models/{_options.Model}:generateContent?key={Uri.EscapeDataString(_options.ApiKey)}";

        var payload = new
        {
            contents = new[]
            {
                new
                {
                    parts = new[]
                    {
                        new { text = prompt }
                    }
                }
            },
            generationConfig = new
            {
                temperature = 0.3,
                responseMimeType = "application/json"
            }
        };

        using var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
        using var response = await _httpClient.PostAsync(endpoint, content, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        using var doc = await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false),
            cancellationToken: cancellationToken).ConfigureAwait(false);

        if (!doc.RootElement.TryGetProperty("candidates", out var candidates) || candidates.GetArrayLength() == 0)
        {
            return string.Empty;
        }

        var firstCandidate = candidates[0];
        if (!firstCandidate.TryGetProperty("content", out var contentElem) ||
            !contentElem.TryGetProperty("parts", out var partsElem) ||
            partsElem.GetArrayLength() == 0)
        {
            return string.Empty;
        }

        return partsElem[0].TryGetProperty("text", out var textElem)
            ? textElem.GetString() ?? string.Empty
            : string.Empty;
    }

    internal static string? ExtractJsonObject(string rawText)
    {
        if (string.IsNullOrWhiteSpace(rawText))
        {
            return null;
        }

        var trimmed = rawText.Trim();
        if (trimmed.StartsWith("`", StringComparison.Ordinal))
        {
            var firstNewLine = trimmed.IndexOf('\n');
            if (firstNewLine >= 0)
            {
                trimmed = trimmed[(firstNewLine + 1)..];
            }
            var lastFence = trimmed.LastIndexOf("`", StringComparison.Ordinal);
            if (lastFence >= 0)
            {
                trimmed = trimmed[..lastFence];
            }
            trimmed = trimmed.Trim();
        }

        var start = trimmed.IndexOf('{');
        var end = trimmed.LastIndexOf('}');
        if (start < 0 || end <= start)
        {
            return null;
        }

        return trimmed[start..(end + 1)];
    }

    private sealed record SummaryAiDto(
        List<string>? Strengths,
        List<string>? Weaknesses,
        List<string>? TrialChecks,
        string? NextMatchesForecast);

    private sealed record ComparisonAiDto(
        string? Synthesis,
        List<string>? KeyDifferences);
}
