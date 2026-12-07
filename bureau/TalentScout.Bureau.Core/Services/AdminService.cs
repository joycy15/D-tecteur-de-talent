using Microsoft.EntityFrameworkCore;
using TalentScout.Bureau.Core.Data;
using TalentScout.Bureau.Core.Models;

namespace TalentScout.Bureau.Core.Services;

public sealed record LigneCompte(int Id, string Nom, string Email, Role Role, string Rattachement, bool Actif, bool Valide, DateTime CreeLe)
{
    public string Statut => !Actif ? "Désactivé" : Valide ? "Actif" : "À valider";
}
public sealed record ChiffresAdmin(int Clubs, int Joueurs, int Matchs, int Recruteurs, int EnAttente, int Desactives, int Propositions, int Signalements);

public sealed class AdminService(Func<AppDbContext> db)
{
    public async Task<List<LigneCompte>> ComptesAsync(string? recherche = null, Role? role = null, bool seulementEnAttente = false)
    {
        await using var ctx = db();
        var q = ctx.Utilisateurs.Include(u => u.Club).AsQueryable();
        if (role is not null) q = q.Where(u => u.Role == role);
        if (seulementEnAttente) q = q.Where(u => !u.Valide);
        if (!string.IsNullOrWhiteSpace(recherche))
        {
            var r = recherche.Trim().ToLower();
            q = q.Where(u => u.Nom.ToLower().Contains(r) || u.Email.Contains(r));
        }
        var liste = await q.OrderBy(u => u.Valide).ThenBy(u => u.Nom).ToListAsync();
        return liste.Select(u => new LigneCompte(u.Id, u.Nom, u.Email, u.Role,
            u.Club?.Nom ?? u.Organisation ?? (u.Role == Role.Recruteur ? "Indépendant" : "—"),
            u.Actif, u.Valide, u.CreeLe)).ToList();
    }

    /// <summary>Valide un compte ; pour un compte club, le club devient visible aussi.</summary>
    public async Task ValiderAsync(int utilisateurId)
    {
        await using var ctx = db();
        var u = await ctx.Utilisateurs.Include(x => x.Club).FirstAsync(x => x.Id == utilisateurId);
        u.Valide = true;
        if (u.Role == Role.Club && u.Club is not null) u.Club.Valide = true;
        await ctx.SaveChangesAsync();
    }

    public async Task<string?> ChangerActifAsync(int utilisateurId, bool actif, int adminId)
    {
        if (utilisateurId == adminId && !actif) return "Tu ne peux pas désactiver ton propre compte.";
        await using var ctx = db();
        var u = await ctx.Utilisateurs.FindAsync(utilisateurId);
        if (u is null) return "Compte introuvable.";
        u.Actif = actif;
        await ctx.SaveChangesAsync();
        return null;
    }

    public async Task<ChiffresAdmin> ChiffresAsync()
    {
        await using var ctx = db();
        return new ChiffresAdmin(
            await ctx.Clubs.CountAsync(c => c.Valide && !c.HorsAppli),
            await ctx.Joueurs.CountAsync(),
            await ctx.Matchs.CountAsync(),
            await ctx.Utilisateurs.CountAsync(u => u.Role == Role.Recruteur && u.Valide),
            await ctx.Utilisateurs.CountAsync(u => !u.Valide),
            await ctx.Utilisateurs.CountAsync(u => !u.Actif),
            await ctx.Propositions.CountAsync(),
            await ctx.Propositions.CountAsync(p => p.Signalee));
    }
}
