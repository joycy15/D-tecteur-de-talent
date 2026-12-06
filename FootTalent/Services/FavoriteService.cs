using FootTalent.Data;
using FootTalent.Models;
using Microsoft.EntityFrameworkCore;

namespace FootTalent.Services;

public class FavoriteService(IDbContextFactory<AppDbContext> factory, PlayerService players)
{
    public async Task<bool> IsFavoriteAsync(int recruiterId, int playerId)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Favorites.AnyAsync(f => f.RecruiterId == recruiterId && f.PlayerId == playerId);
    }

    /// <summary>Ajoute ou retire des favoris. Retourne true si le joueur est maintenant en favori.</summary>
    public async Task<bool> ToggleAsync(int recruiterId, int playerId)
    {
        await using var db = await factory.CreateDbContextAsync();
        var existing = await db.Favorites.FirstOrDefaultAsync(f => f.RecruiterId == recruiterId && f.PlayerId == playerId);
        if (existing != null)
        {
            db.Favorites.Remove(existing);
            await db.SaveChangesAsync();
            return false;
        }

        if (!await db.Players.AnyAsync(p => p.Id == playerId)) return false;
        db.Favorites.Add(new Favorite { RecruiterId = recruiterId, PlayerId = playerId });
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<List<FavoriteItem>> ListAsync(int recruiterId)
    {
        List<Favorite> favs;
        Dictionary<int, string> notes;
        await using (var db = await factory.CreateDbContextAsync())
        {
            favs = await db.Favorites.AsNoTracking()
                .Where(f => f.RecruiterId == recruiterId)
                .OrderByDescending(f => f.CreatedAt)
                .ToListAsync();
            notes = await db.PrivateNotes.AsNoTracking()
                .Where(n => n.RecruiterId == recruiterId)
                .ToDictionaryAsync(n => n.PlayerId, n => n.Text);
        }

        var summaries = (await players.ListSummariesAsync(favs.Select(f => f.PlayerId)))
            .ToDictionary(s => s.Player.Id);

        return favs.Where(f => summaries.ContainsKey(f.PlayerId))
            .Select(f => new FavoriteItem
            {
                Summary = summaries[f.PlayerId],
                NoteText = notes.TryGetValue(f.PlayerId, out var t) ? t : "",
                AddedAt = f.CreatedAt
            }).ToList();
    }
}
