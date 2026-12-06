using Microsoft.EntityFrameworkCore;
using TalentScout.Web.Data;
using TalentScout.Web.Models;

namespace TalentScout.Web.Services;

/// <summary>Notifications dans l'application : création par les autres services, lecture et « marquer comme lu » par l'utilisateur.</summary>
public sealed class NotificationService(IDbContextFactory<ApplicationDbContext> factory)
{
    public async Task CreerAsync(string? userId, string texte, string? lien = null)
    {
        if (string.IsNullOrEmpty(userId)) return;
        await using var db = await factory.CreateDbContextAsync();
        db.Notifications.Add(new Notification { UserId = userId, Texte = texte, Lien = lien });
        await db.SaveChangesAsync();
    }

    /// <summary>Prévient tous les comptes actifs d'un rôle (par exemple les administrateurs).</summary>
    public async Task CreerPourRoleAsync(string role, string texte, string? lien = null)
    {
        await using var db = await factory.CreateDbContextAsync();
        var ids = await (from ur in db.UserRoles
                         join r in db.Roles on ur.RoleId equals r.Id
                         join u in db.Users on ur.UserId equals u.Id
                         where r.Name == role && u.Actif
                         select u.Id).ToListAsync();
        foreach (var id in ids) db.Notifications.Add(new Notification { UserId = id, Texte = texte, Lien = lien });
        await db.SaveChangesAsync();
    }

    public async Task<int> NombreNonLuesAsync(string userId)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Notifications.CountAsync(n => n.UserId == userId && !n.Lue);
    }

    public async Task<IReadOnlyList<Notification>> ListerAsync(string userId, int max = 50)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Notifications.AsNoTracking().Where(n => n.UserId == userId)
            .OrderByDescending(n => n.Date).Take(max).ToListAsync();
    }

    public async Task MarquerToutesLuesAsync(string userId)
    {
        await using var db = await factory.CreateDbContextAsync();
        foreach (var n in await db.Notifications.Where(n => n.UserId == userId && !n.Lue).ToListAsync()) n.Lue = true;
        await db.SaveChangesAsync();
    }

    public async Task MarquerLueAsync(string userId, int id)
    {
        await using var db = await factory.CreateDbContextAsync();
        foreach (var n in await db.Notifications.Where(n => n.UserId == userId && n.Id == id).ToListAsync()) n.Lue = true;
        await db.SaveChangesAsync();
    }
}
