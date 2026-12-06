using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TalentScout.Web.Data;

namespace TalentScout.Web.Services;

public sealed record LigneUtilisateur(string Id, string Nom, string Email, string Role, bool Actif, bool Valide);

public sealed record StatsAdmin(int Joueurs, int Recruteurs, int RecruteursAValider, int ComptesDesactives, int Matchs, int Medias, int MediasSignales, int DemandesEnAttente);

/// <summary>Gestion des comptes par l'administrateur (activer / désactiver, valider un recruteur).</summary>
public sealed class AdminService(UserManager<ApplicationUser> users, IDbContextFactory<ApplicationDbContext> factory, NotificationService notifications)
{
    public async Task<IReadOnlyList<LigneUtilisateur>> ListerAsync()
    {
        var tous = await users.Users.AsNoTracking().OrderBy(u => u.NomAffiche).ToListAsync();
        var lignes = new List<LigneUtilisateur>();
        foreach (var u in tous)
        {
            var roles = await users.GetRolesAsync(u);
            lignes.Add(new LigneUtilisateur(u.Id, u.NomAffiche, u.Email ?? "", roles.FirstOrDefault() ?? "", u.Actif, u.Valide));
        }
        return lignes.OrderBy(l => l.Role).ThenBy(l => l.Nom).ToList();
    }

    public async Task<(bool Ok, string Message)> DefinirActifAsync(string adminId, string userId, bool actif)
    {
        if (adminId == userId && !actif) return (false, "Vous ne pouvez pas désactiver votre propre compte.");
        var user = await users.FindByIdAsync(userId);
        if (user is null) return (false, "Utilisateur introuvable.");
        user.Actif = actif;
        await users.UpdateAsync(user);
        if (!actif) await users.UpdateSecurityStampAsync(user); // invalide les sessions ouvertes
        else await notifications.CreerAsync(user.Id, "Votre compte a été réactivé par un administrateur.");
        return (true, actif ? $"{user.NomAffiche} peut de nouveau se connecter." : $"{user.NomAffiche} ne peut plus se connecter.");
    }

    public async Task<StatsAdmin> StatsAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        var recruteurs = await users.GetUsersInRoleAsync(Roles.Recruteur);
        return new StatsAdmin(
            await db.Joueurs.CountAsync(),
            recruteurs.Count,
            recruteurs.Count(r => !r.Valide && r.Actif),
            await db.Users.CountAsync(u => !u.Actif),
            await db.Performances.CountAsync(),
            await db.Medias.CountAsync(),
            await db.Medias.CountAsync(m => m.Signale),
            await db.Demandes.CountAsync(d => d.Statut == Models.StatutContact.EnAttente));
    }

    public async Task<bool> ValiderRecruteurAsync(string userId)
    {
        var user = await users.FindByIdAsync(userId);
        if (user is null || !await users.IsInRoleAsync(user, Roles.Recruteur)) return false;
        user.Valide = true;
        await users.UpdateAsync(user);
        await notifications.CreerAsync(user.Id, "Votre compte recruteur a été validé : vous pouvez maintenant demander des contacts.", "joueurs");
        return true;
    }
}
