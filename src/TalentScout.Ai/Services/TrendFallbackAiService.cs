using TalentScout.Ai.Contracts;

namespace TalentScout.Ai.Services;

public sealed class TrendFallbackAiService
{
    public PlayerSummaryReport BuildSummaryFallback(PlayerAiContext player)
    {
        var trendLabel = player.IsTrendingUp ? "en hausse" : "en baisse";
        var strengths = new List<string>
        {
            $"Score actuel : {player.ScoreOutOfHundred:0.#}/100 (tendance {trendLabel}).",
            $"Poste : {player.Position} | Pied fort : {player.PreferredFoot} | Club : {player.Club}."
        };

        if (player.RecentMatches.Count > 0)
        {
            strengths.Add($"Sur les {player.RecentMatches.Count} derniers matchs : {player.RecentMatches.Sum(m => m.Goals)} but(s) et {player.RecentMatches.Sum(m => m.Assists)} passe(s) décisive(s).");
        }

        var weaknesses = new List<string>
        {
            player.IsTrendingUp
                ? "À confirmer face à une opposition plus élevée et sur la durée."
                : "Dynamique en baisse : régularité des performances à consolider."
        };

        var trialChecks = new List<string>
        {
            $"Observer l'impact au poste de {player.Position} et le volume de jeu sur un match complet.",
            "Évaluer la prise de décision et la constance sous pression."
        };

        var forecast = player.IsTrendingUp
            ? $"Dynamique {trendLabel} : potentiel de confirmation sur les prochains matchs si l'intensité et la régularité suivent."
            : $"Dynamique {trendLabel} : prochains matchs importants pour inverser la courbe et stabiliser le score.";

        return new PlayerSummaryReport(strengths, weaknesses, trialChecks, forecast, IsFallback: true);
    }
}
