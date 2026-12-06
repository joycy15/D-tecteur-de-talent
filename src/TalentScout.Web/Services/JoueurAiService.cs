using Microsoft.EntityFrameworkCore;
using TalentScout.Ai.Contracts;
using TalentScout.Ai.Services;
using TalentScout.Web.Data;

namespace TalentScout.Web.Services;

/// <summary>Prépare les données d'un joueur pour la bibliothèque IA (Gemini, avec repli sur la tendance).</summary>
public sealed class JoueurAiService(IDbContextFactory<ApplicationDbContext> factory, ITalentAiService ai)
{
    public async Task<PlayerSummaryReport?> FicheResumeAsync(int joueurId, CancellationToken cancellationToken = default)
    {
        var contexte = await ConstruireContexteAsync(joueurId, cancellationToken);
        return contexte is null ? null : await ai.GeneratePlayerSummaryAsync(contexte, cancellationToken);
    }

    public async Task<PlayerComparisonReport?> ComparerAsync(IReadOnlyList<int> joueurIds, CancellationToken cancellationToken = default)
    {
        var contextes = new List<PlayerAiContext>();
        foreach (var id in joueurIds)
        {
            var contexte = await ConstruireContexteAsync(id, cancellationToken);
            if (contexte is not null) contextes.Add(contexte);
        }
        return contextes.Count < 2 ? null : await ai.ComparePlayersAsync(contextes, cancellationToken);
    }

    private async Task<PlayerAiContext?> ConstruireContexteAsync(int joueurId, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var joueur = await db.Joueurs.AsNoTracking()
            .Include(j => j.Performances).ThenInclude(p => p.Match)
            .FirstOrDefaultAsync(j => j.Id == joueurId, cancellationToken);
        if (joueur is null) return null;

        var perfs = joueur.Performances.OrderBy(p => p.Match!.Date).ToList();
        var notes = perfs.Select(p => p.Note).ToList();
        var recents = perfs.TakeLast(5).Select(p => new PlayerMatchSnapshot(
            p.Match!.Date, p.Match.Adversaire, p.Minutes, p.Buts, p.PassesDecisives, p.Note)).ToList();

        return new PlayerAiContext(
            $"{joueur.Prenom} {joueur.Nom}",
            ScoreCalculator.Age(joueur.DateNaissance, DateOnly.FromDateTime(DateTime.Today)),
            joueur.Poste.ToString(), joueur.PiedFort, joueur.Club,
            ScoreCalculator.Score(perfs) ?? 0,
            ScoreCalculator.TendanceDe(notes) == Tendance.Hausse,
            recents);
    }
}
