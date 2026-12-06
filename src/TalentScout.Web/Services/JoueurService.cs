using Microsoft.EntityFrameworkCore;
using TalentScout.Web.Data;
using TalentScout.Web.Models;

namespace TalentScout.Web.Services;

public sealed record JoueurResume(
    int Id, string NomComplet, int Age, Poste Poste, string PiedFort, string Ville, string Club,
    double? Score, Tendance Tendance, int NbMatchs, int NbMedias, bool Verifie = false, string? PhotoUrl = null);

public sealed record LigneMatch(int Id, DateOnly Date, string Adversaire, int Minutes, int Buts, int PassesDecisives, double Note,
    int CartonsJaunes = 0, int CartonsRouges = 0, string MotifCartons = "", string Score = "", int NbJoueurs = 1, string Competition = "");

public sealed record FicheJoueur(
    JoueurResume Resume, IReadOnlyList<LigneMatch> Matchs, int? Rang, int NbPairs, string TrancheLibelle, double? ScoreMoyenPairs);

public sealed class JoueurService(IDbContextFactory<ApplicationDbContext> factory)
{
    public async Task<IReadOnlyList<JoueurResume>> ListerAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        var joueurs = await db.Joueurs.AsNoTracking()
            .Include(j => j.Performances).ThenInclude(p => p.Match)
            .Include(j => j.Medias)
            .ToListAsync();
        return joueurs.Select(Resumer).OrderByDescending(j => j.Score ?? -1).ThenBy(j => j.NomComplet).ToList();
    }

    public async Task<FicheJoueur?> ObtenirAsync(int id)
    {
        var tous = await ListerAsync();
        var resume = tous.FirstOrDefault(j => j.Id == id);
        if (resume is null) return null;

        await using var db = await factory.CreateDbContextAsync();
        var matchs = await db.Performances.AsNoTracking().Where(p => p.JoueurId == id)
            .OrderByDescending(p => p.Match!.Date)
            .Select(p => new LigneMatch(p.Id, p.Match!.Date, p.Match.Adversaire, p.Minutes, p.Buts, p.PassesDecisives, p.Note,
                p.CartonsJaunes, p.CartonsRouges, p.MotifCartons, p.Match.ButsEquipe + "-" + p.Match.ButsAdversaire, p.Match.Performances.Count, p.Match.Competition))
            .ToListAsync();

        // Comparaison avec les joueurs du même poste et de la même tranche d'âge.
        var tranche = ScoreCalculator.TrancheAge(resume.Age);
        var pairs = tous.Where(j => j.Poste == resume.Poste && j.Age >= tranche.Min && j.Age <= tranche.Max && j.Score is not null).ToList();
        int? rang = resume.Score is null ? null : pairs.Count(j => j.Score > resume.Score) + 1;
        double? moyenne = pairs.Count == 0 ? null : Math.Round(pairs.Average(j => j.Score!.Value), 1);
        return new FicheJoueur(resume, matchs, rang, pairs.Count, tranche.Libelle, moyenne);
    }

    public async Task<string?> PhotoAsync(int id)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Joueurs.AsNoTracking().Where(j => j.Id == id).Select(j => j.PhotoUrl).FirstOrDefaultAsync();
    }

    /// <summary>Notes de match de chaque joueur, par ordre chronologique (pour les graphiques).</summary>
    public async Task<IReadOnlyDictionary<int, IReadOnlyList<PointNote>>> NotesParJoueurAsync(IEnumerable<int> ids)
    {
        var liste = ids.ToList();
        await using var db = await factory.CreateDbContextAsync();
        var lignes = await db.Performances.AsNoTracking().Where(p => liste.Contains(p.JoueurId))
            .Select(p => new { p.JoueurId, p.Match!.Date, p.Match.Adversaire, p.Note }).ToListAsync();
        return liste.ToDictionary(id => id, id => (IReadOnlyList<PointNote>)lignes.Where(l => l.JoueurId == id)
            .OrderBy(l => l.Date).Select(l => new PointNote(l.Date, l.Note, l.Adversaire)).ToList());
    }

    private static JoueurResume Resumer(Joueur j)
    {
        var notes = j.Performances.OrderBy(p => p.Match!.Date).Select(p => p.Note).ToList();
        return new JoueurResume(
            j.Id, $"{j.Prenom} {j.Nom}", ScoreCalculator.Age(j.DateNaissance, DateOnly.FromDateTime(DateTime.Today)),
            j.Poste, j.PiedFort, j.Ville, j.Club,
            ScoreCalculator.Score(j.Performances), ScoreCalculator.TendanceDe(notes), j.Performances.Count, j.Medias.Count, j.Verifie, j.PhotoUrl);
    }
}
