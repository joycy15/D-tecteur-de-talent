using FootTalent.Models;

namespace FootTalent.Services;

/// <summary>
/// POINT D'ENTRÉE POUR LE MEMBRE 5 (IA).
/// Il écrit une classe qui implémente cette interface (appel à ChatGPT/Claude) et remplace
/// l'enregistrement dans Program.cs :
///     builder.Services.AddScoped&lt;IPlayerAdviceProvider, SonIaProvider&gt;();
/// S'il n'y a pas de réponse de l'IA, il peut retomber sur TrendAdviceProvider (secours).
/// </summary>
public interface IPlayerAdviceProvider
{
    Task<PlayerAdvice> GetAdviceAsync(PlayerFiche fiche);
}

/// <summary>Conseils « de secours » calculés à partir des stats (sans IA), comme demandé dans le cahier des charges.</summary>
public class TrendAdviceProvider : IPlayerAdviceProvider
{
    public Task<PlayerAdvice> GetAdviceAsync(PlayerFiche fiche)
    {
        var advice = new PlayerAdvice { FromAi = false };
        var stats = fiche.Stats;

        if (stats.Count == 0)
        {
            advice.Summary = "Aucun match enregistré : il n'y a pas encore de conseils à te donner.";
            return Task.FromResult(advice);
        }

        var avgRating = stats.Average(s => s.Rating);
        var goalsPerMatch = stats.Average(s => (double)s.Goals);
        var assistsPerMatch = stats.Average(s => (double)s.Assists);
        var avgMinutes = stats.Average(s => (double)s.Minutes);

        if (fiche.Trend == Trend.Up)
            advice.Strengths.Add("Tes derniers matchs sont meilleurs que les précédents : continue sur cette lancée.");
        else if (fiche.Trend == Trend.Down)
            advice.Weaknesses.Add("Tes notes sont en baisse : analyse tes derniers matchs avec ton entraîneur.");

        if (avgRating >= 7)
            advice.Strengths.Add($"Régularité : ta note moyenne est de {avgRating:0.0}/10.");
        else if (avgRating < 6)
            advice.Weaknesses.Add($"Ta note moyenne ({avgRating:0.0}/10) est basse : travaille les bases de ton poste.");

        if (goalsPerMatch >= 0.5)
            advice.Strengths.Add("Tu es décisif devant le but.");
        else if (fiche.Player.Position == "Attaquant" && goalsPerMatch < 0.3)
            advice.Weaknesses.Add("Peu de buts pour un attaquant : travaille la finition.");

        if (assistsPerMatch >= 0.3)
            advice.Strengths.Add("Tu crées des occasions pour tes coéquipiers (passes décisives).");

        if (avgMinutes >= 75)
            advice.Strengths.Add("Tu joues beaucoup de minutes : l'entraîneur te fait confiance.");
        else if (avgMinutes < 45)
            advice.Weaknesses.Add("Ton temps de jeu est limité : montre-toi à l'entraînement pour jouer plus.");

        if (stats.Count < 5)
            advice.Weaknesses.Add("Moins de 5 matchs enregistrés : ton score n'est pas encore très fiable.");

        advice.Summary = fiche.Trend switch
        {
            Trend.Up => "Ta progression est positive. Garde ton rythme.",
            Trend.Down => "Ta forme est en baisse récemment. Pas de panique, identifie ce qui a changé.",
            _ => "Il faut encore quelques matchs pour dégager une tendance."
        };
        return Task.FromResult(advice);
    }
}
