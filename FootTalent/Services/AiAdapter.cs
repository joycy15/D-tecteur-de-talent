using FootTalent.Models;
using TalentScout.Ai.Contracts;
using TalentScout.Ai.Services;

namespace FootTalent.Services;

/// <summary>Convertit une fiche joueur FootTalent vers le contexte de la bibliothèque IA (membre 5).</summary>
public static class AiMapper
{
    public static PlayerAiContext ToContext(PlayerFiche fiche)
    {
        var recents = fiche.Stats.TakeLast(5).Select(s => new PlayerMatchSnapshot(
            DateOnly.FromDateTime(s.Match.Date), s.Match.Opponent, s.Minutes, s.Goals, s.Assists, s.Rating)).ToList();
        return new PlayerAiContext(
            fiche.Player.Name, fiche.Player.Age, fiche.Player.Position, fiche.Player.PreferredFoot, fiche.Player.Club,
            fiche.Score ?? 0, fiche.Trend == Trend.Up, recents);
    }
}

/// <summary>Conseils du joueur (écran « Mes conseils ») produits par l'IA, avec repli automatique sur la tendance.</summary>
public class AiAdviceProvider(ITalentAiService ai) : IPlayerAdviceProvider
{
    public async Task<PlayerAdvice> GetAdviceAsync(PlayerFiche fiche)
    {
        if (fiche.Stats.Count == 0) return await new TrendAdviceProvider().GetAdviceAsync(fiche);
        try
        {
            var report = await ai.GeneratePlayerSummaryAsync(AiMapper.ToContext(fiche));
            return new PlayerAdvice
            {
                Summary = report.NextMatchesForecast,
                Strengths = report.Strengths.ToList(),
                Weaknesses = report.Weaknesses.ToList(),
                FromAi = !report.IsFallback
            };
        }
        catch
        {
            return await new TrendAdviceProvider().GetAdviceAsync(fiche);
        }
    }
}
