using System.Text;
using TalentScout.Ai.Contracts;

namespace TalentScout.Ai.Services;

public interface ITalentAiService
{
    Task<PlayerSummaryReport> GeneratePlayerSummaryAsync(PlayerAiContext player, CancellationToken cancellationToken = default);
    Task<PlayerComparisonReport> ComparePlayersAsync(IReadOnlyList<PlayerAiContext> players, CancellationToken cancellationToken = default);
}

public static class TalentAiPromptBuilder
{
    public static string BuildSummaryPrompt(PlayerAiContext player)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Tu es un analyste recrutement football. Analyse ce joueur et réponds uniquement en JSON valide.");
        sb.AppendLine($"Joueur : {player.Name}, {player.Age} ans, Poste : {player.Position}, Pied fort : {player.PreferredFoot}, Club : {player.Club}.");
        sb.AppendLine($"Score actuel : {player.ScoreOutOfHundred:0.#}/100 | Tendance : {(player.IsTrendingUp ? "En hausse" : "En baisse")}.");
        sb.AppendLine("Derniers matchs :");

        foreach (var m in player.RecentMatches)
        {
            sb.AppendLine($"- {m.Date:yyyy-MM-dd} vs {m.Opponent} : {m.Minutes} min, {m.Goals} but(s), {m.Assists} passe(s), note {m.RatingOutOfTen:0.#}/10");
        }

        sb.AppendLine("Format JSON attendu : { \"strengths\": [\"...\"], \"weaknesses\": [\"...\"], \"trialChecks\": [\"...\"], \"nextMatchesForecast\": \"...\" }");
        return sb.ToString();
    }

    public static string BuildComparisonPrompt(IReadOnlyList<PlayerAiContext> players)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Compare ces 2 à 3 joueurs de football pour aider un recruteur. Réponds uniquement en JSON valide.");

        foreach (var p in players.Take(3))
        {
            sb.AppendLine($"- {p.Name} ({p.Age} ans, {p.Position}, pied {p.PreferredFoot}, {p.Club}) : score {p.ScoreOutOfHundred:0.#}/100, tendance {(p.IsTrendingUp ? "en hausse" : "en baisse")}.");
        }

        sb.AppendLine("Format JSON attendu : { \"synthesis\": \"...\", \"keyDifferences\": [\"...\"] }");
        return sb.ToString();
    }
}
