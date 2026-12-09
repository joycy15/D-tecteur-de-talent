using Microsoft.EntityFrameworkCore;
using TalentScout.Bureau.Core.Data;
using TalentScout.Bureau.Core.Models;

namespace TalentScout.Bureau.Core.Services;

/// <summary>
/// Comptes des joueurs inscrits par leur club : créés automatiquement avec un mot de passe par défaut,
/// que le joueur doit changer à sa première connexion.
/// </summary>
public static class ComptesJoueurs
{
    public const string MotDePasseParDefaut = "Joueur123!";

    /// <summary>Crée le compte du joueur s'il n'en a pas encore (rien si l'e-mail sert déjà à un autre compte). Ne sauvegarde pas.</summary>
    public static async Task<Utilisateur?> CreerSiAbsentAsync(AppDbContext ctx, Joueur j)
    {
        if (string.IsNullOrWhiteSpace(j.Email)) return null;
        if (j.Id != 0 && await ctx.Utilisateurs.AnyAsync(u => u.JoueurId == j.Id)) return null;
        if (await ctx.Utilisateurs.AnyAsync(u => u.Email == j.Email)) return null;
        var u = new Utilisateur
        {
            Email = j.Email, Nom = j.NomComplet, Role = Role.Joueur, ClubId = j.ClubId, Joueur = j,
            HashMotDePasse = MotDePasse.Hacher(MotDePasseParDefaut), Valide = true, DoitChangerMotDePasse = true,
        };
        ctx.Utilisateurs.Add(u);
        return u;
    }

    /// <summary>Au démarrage : chaque joueur d'un club qui n'a pas encore de compte en reçoit un.</summary>
    public static async Task CompleterAsync(AppDbContext ctx)
    {
        var lies = await ctx.Utilisateurs.Where(u => u.JoueurId != null).Select(u => u.JoueurId!.Value).ToListAsync();
        var sansCompte = await ctx.Joueurs.Where(j => j.ClubId != null && j.Email != null && !lies.Contains(j.Id)).ToListAsync();
        foreach (var j in sansCompte) await CreerSiAbsentAsync(ctx, j);
        await ctx.SaveChangesAsync();
    }
}
