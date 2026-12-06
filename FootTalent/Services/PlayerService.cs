using FootTalent.Data;
using FootTalent.Models;
using Microsoft.EntityFrameworkCore;

namespace FootTalent.Services;

public class PlayerService(IDbContextFactory<AppDbContext> factory)
{
    // ---------- Droits ----------
    public static bool CanEdit(Player p, CurrentUser u) =>
        u.IsAdmin
        || (u.IsPlayer && p.UserId == u.Id)
        || (u.IsRecruiter && p.CreatedByRecruiterId == u.Id);

    /// <summary>Un joueur ne voit que sa propre fiche ; recruteurs et admin voient tout.</summary>
    public static bool CanView(Player p, CurrentUser u) =>
        !u.IsPlayer || p.UserId == u.Id;

    // ---------- Lecture ----------
    public async Task<Player?> GetPlayerAsync(int id)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Players.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id);
    }

    public async Task<Player?> GetByUserIdAsync(int userId)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Players.AsNoTracking().FirstOrDefaultAsync(p => p.UserId == userId);
    }

    public async Task<PlayerFiche?> GetFicheAsync(int id)
    {
        await using var db = await factory.CreateDbContextAsync();
        var player = await db.Players.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id);
        if (player == null) return null;

        var stats = await db.PlayerStats.AsNoTracking()
            .Include(s => s.Match)
            .Where(s => s.PlayerId == id)
            .ToListAsync();
        stats = stats.OrderBy(s => s.Match.Date).ThenBy(s => s.Id).ToList();

        var media = await db.MediaItems.AsNoTracking()
            .Where(m => m.PlayerId == id && !m.IsHidden)
            .OrderBy(m => m.Id)
            .ToListAsync();

        var ratings = stats.Select(s => s.Rating).ToList();
        var history = ScoreCalculator.History(stats);

        return new PlayerFiche
        {
            Player = player,
            Stats = stats,
            Media = media,
            History = history,
            Score = ScoreCalculator.CurrentScore(ratings),
            Trend = ScoreCalculator.GetTrend(ratings)
        };
    }

    /// <summary>Liste de joueurs avec leur score et leur tendance (ids = null → tous).</summary>
    public async Task<List<PlayerSummary>> ListSummariesAsync(IEnumerable<int>? ids = null)
    {
        await using var db = await factory.CreateDbContextAsync();

        IQueryable<Player> query = db.Players.AsNoTracking();
        if (ids != null)
        {
            var idList = ids.ToList();
            query = query.Where(p => idList.Contains(p.Id));
        }
        var players = await query.OrderBy(p => p.Name).ToListAsync();
        var playerIds = players.Select(p => p.Id).ToList();

        var rows = await db.PlayerStats.AsNoTracking()
            .Where(s => playerIds.Contains(s.PlayerId))
            .Select(s => new { s.PlayerId, s.Match.Date, s.Id, s.Rating })
            .ToListAsync();

        var byPlayer = rows
            .GroupBy(r => r.PlayerId)
            .ToDictionary(g => g.Key, g => g.OrderBy(r => r.Date).ThenBy(r => r.Id).Select(r => r.Rating).ToList());

        return players.Select(p =>
        {
            byPlayer.TryGetValue(p.Id, out var ratings);
            ratings ??= new List<double>();
            return new PlayerSummary
            {
                Player = p,
                Score = ScoreCalculator.CurrentScore(ratings),
                Trend = ScoreCalculator.GetTrend(ratings),
                MatchCount = ratings.Count
            };
        }).ToList();
    }

    // ---------- Mon niveau ----------
    public async Task<LevelInfo?> GetLevelAsync(int playerId)
    {
        await using var db = await factory.CreateDbContextAsync();
        var me = await db.Players.AsNoTracking().FirstOrDefaultAsync(p => p.Id == playerId);
        if (me == null) return null;

        var (min, max, label) = ScoreCalculator.AgeBracket(me.Age);
        var peerIds = await db.Players.AsNoTracking()
            .Where(p => p.Position == me.Position && p.Age >= min && p.Age <= max)
            .Select(p => p.Id)
            .ToListAsync();

        var peers = await ListSummariesAsync(peerIds);
        var scored = peers.Where(p => p.Score != null).ToList();
        var mine = scored.FirstOrDefault(p => p.Player.Id == playerId);

        var info = new LevelInfo { Position = me.Position, AgeLabel = label, GroupSize = scored.Count };
        if (mine?.Score != null)
        {
            info.PlayerScore = mine.Score;
            info.Rank = 1 + scored.Count(p => p.Score > mine.Score);
            info.GroupAverage = Math.Round(scored.Average(p => p.Score!.Value), 1);
        }
        return info;
    }

    // ---------- Administration ----------
    public async Task<bool> SetVerifiedAsync(CurrentUser admin, int playerId, bool verified)
    {
        if (!admin.IsAdmin) return false;
        await using var db = await factory.CreateDbContextAsync();
        var p = await db.Players.FirstOrDefaultAsync(x => x.Id == playerId);
        if (p == null) return false;
        p.IsVerified = verified;
        await db.SaveChangesAsync();
        return true;
    }

    /// <summary>Supprime un joueur et tout ce qui le concerne (stats, médias, favoris, notes, contacts).</summary>
    public async Task<bool> DeleteAsync(CurrentUser admin, int playerId)
    {
        if (!admin.IsAdmin) return false;
        await using var db = await factory.CreateDbContextAsync();
        var p = await db.Players.FirstOrDefaultAsync(x => x.Id == playerId);
        if (p == null) return false;
        db.PlayerStats.RemoveRange(db.PlayerStats.Where(x => x.PlayerId == playerId));
        db.MediaItems.RemoveRange(db.MediaItems.Where(x => x.PlayerId == playerId));
        db.Favorites.RemoveRange(db.Favorites.Where(x => x.PlayerId == playerId));
        db.PrivateNotes.RemoveRange(db.PrivateNotes.Where(x => x.PlayerId == playerId));
        db.ContactRequests.RemoveRange(db.ContactRequests.Where(x => x.PlayerId == playerId));
        db.Players.Remove(p);
        await db.SaveChangesAsync();
        return true;
    }

    // ---------- Écriture ----------
    /// <summary>Crée (id = null) ou modifie un joueur. Retourne l'id, ou null si l'action n'est pas autorisée.</summary>
    public async Task<int?> SaveAsync(int? id, PlayerForm form, CurrentUser user)
    {
        await using var db = await factory.CreateDbContextAsync();
        Player? p;

        if (id == null)
        {
            if (user.IsPlayer) return null; // un joueur ne crée pas d'autres joueurs
            p = new Player { CreatedByRecruiterId = user.IsRecruiter ? user.Id : null };
            db.Players.Add(p);
        }
        else
        {
            p = await db.Players.FirstOrDefaultAsync(x => x.Id == id.Value);
            if (p == null || !CanEdit(p, user)) return null;
        }

        p.Name = form.Name.Trim();
        p.Age = form.Age;
        p.Position = Positions.All.Contains(form.Position) ? form.Position : "Milieu";
        p.PreferredFoot = Feet.All.Contains(form.PreferredFoot) ? form.PreferredFoot : "Droit";
        p.City = (form.City ?? "").Trim();
        p.Club = (form.Club ?? "").Trim();
        p.PhotoUrl = string.IsNullOrWhiteSpace(form.PhotoUrl) ? null : form.PhotoUrl;

        await db.SaveChangesAsync();
        return p.Id;
    }
}
