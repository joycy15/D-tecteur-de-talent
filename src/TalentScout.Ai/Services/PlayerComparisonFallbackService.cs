using TalentScout.Ai.Contracts;

namespace TalentScout.Ai.Services;

public sealed class PlayerComparisonFallbackService
{
    public PlayerComparisonReport BuildComparisonFallback(IReadOnlyList<PlayerAiContext> players)
    {
        if (players is null || players.Count < 2)
        {
            throw new ArgumentException("Au moins 2 joueurs sont requis pour une comparaison.", nameof(players));
        }

        var selected = players.Take(3).ToList();
        var leader = selected.OrderByDescending(p => p.ScoreOutOfHundred).First();
        var names = selected.Select(p => p.Name).ToList();

        var synthesis = $"Comparaison sur {selected.Count} profils : {leader.Name} affiche actuellement le meilleur score ({leader.ScoreOutOfHundred:0.#}/100, dynamique {(leader.IsTrendingUp ? "en hausse" : "en baisse")}).";

        var differences = selected
            .Select(p => $"{p.Name} ({p.Position}, {p.Age} ans, {p.Club}) : score {p.ScoreOutOfHundred:0.#}/100, dynamique {(p.IsTrendingUp ? "en hausse" : "en baisse")}.")
            .ToList();

        return new PlayerComparisonReport(names, synthesis, differences, IsFallback: true);
    }
}
