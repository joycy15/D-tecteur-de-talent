using Microsoft.EntityFrameworkCore;
using TalentScout.Bureau.Core.Data;
using TalentScout.Bureau.Core.Models;

namespace TalentScout.Bureau.Core.Services;

public sealed record FiltreJoueurs(int? ClubId = null, string? Recherche = null, string? Poste = null, int? AgeMin = null, int? AgeMax = null);

public sealed class JoueurService(Func<AppDbContext> db)
{
    public static readonly string[] Postes = ["Gardien", "Défenseur", "Milieu", "Attaquant"];

    /// <summary>Joueurs que l'utilisateur a le droit de voir, filtrés.</summary>
    public async Task<List<Joueur>> ListeAsync(Utilisateur moi, FiltreJoueurs f)
    {
        await using var ctx = db();
        var q = ctx.Joueurs.Include(j => j.Club).AsQueryable();
        q = moi.Role switch
        {
            Role.Admin => q,
            Role.Joueur => q.Where(j => j.Id == moi.JoueurId),
            Role.Club => q.Where(j => j.ClubId == moi.ClubId || j.VisibleRecruteurs),
            _ => q.Where(j => j.VisibleRecruteurs),
        };
        if (f.ClubId is not null) q = q.Where(j => j.ClubId == f.ClubId);
        if (!string.IsNullOrWhiteSpace(f.Poste)) q = q.Where(j => j.Poste == f.Poste);
        if (!string.IsNullOrWhiteSpace(f.Recherche))
        {
            var r = f.Recherche.Trim().ToLower();
            q = q.Where(j => (j.Prenom + " " + j.Nom).ToLower().Contains(r));
        }
        var aujourdhui = DateOnly.FromDateTime(DateTime.Today);
        if (f.AgeMin is not null) q = q.Where(j => j.DateNaissance <= aujourdhui.AddYears(-f.AgeMin.Value));
        if (f.AgeMax is not null) q = q.Where(j => j.DateNaissance > aujourdhui.AddYears(-f.AgeMax.Value - 1));
        return await q.OrderBy(j => j.Nom).ThenBy(j => j.Prenom).ToListAsync();
    }

    /// <summary>Fiche complète : matchs joués (avec les clubs) et tests physiques.</summary>
    public async Task<Joueur?> ChargerAsync(int id)
    {
        await using var ctx = db();
        return await ctx.Joueurs.Include(j => j.Club)
            .Include(j => j.Participations).ThenInclude(p => p.Match).ThenInclude(m => m!.ClubDomicile)
            .Include(j => j.Participations).ThenInclude(p => p.Match).ThenInclude(m => m!.ClubExterieur)
            .Include(j => j.Tests)
            .AsSplitQuery().FirstOrDefaultAsync(j => j.Id == id);
    }

    public static string? Verifier(Joueur j)
    {
        if (string.IsNullOrWhiteSpace(j.Prenom) || string.IsNullOrWhiteSpace(j.Nom)) return "Le prénom et le nom sont obligatoires.";
        if (!Postes.Contains(j.Poste)) return "Choisis un poste.";
        var age = Classements.Age(j.DateNaissance, DateOnly.FromDateTime(DateTime.Today));
        if (age < 8 || age > 45) return "La date de naissance semble incorrecte.";
        if (string.IsNullOrWhiteSpace(j.Email)) return "L'e-mail du joueur est obligatoire.";
        if (!System.Text.RegularExpressions.Regex.IsMatch(j.Email.Trim(), @"^[^@\s]+@[^@\s]+\.[^@\s]{2,}$")) return "L'e-mail du joueur est invalide (exemple : prenom.nom@gmail.com).";
        if (j.Photo is { Length: > 5_000_000 }) return "La photo est trop lourde (5 Mo au maximum).";
        return null;
    }

    /// <summary>Crée ou modifie un joueur. Un club n'inscrit que dans son propre club.</summary>
    public async Task<string?> EnregistrerAsync(Joueur j, Utilisateur moi)
    {
        if (moi.Role == Role.Club) j.ClubId = moi.ClubId;
        if (moi.Role == Role.Joueur) j.ClubId = null; // le joueur indépendant ne peut pas se rattacher lui-même à un club
        if (!Droits.PeutModifierJoueur(moi, j)) return "Tu ne peux modifier que les joueurs de ton club.";
        if (Verifier(j) is { } erreur) return erreur;
        j.Email = string.IsNullOrWhiteSpace(j.Email) ? null : AuthService.Normaliser(j.Email);

        await using var ctx = db();
        if (j.Email is not null && await ctx.Joueurs.AnyAsync(x => x.Email == j.Email && x.Id != j.Id))
            return "Un autre joueur utilise déjà cet e-mail.";
        var compte = j.Id == 0 ? null : await ctx.Utilisateurs.FirstOrDefaultAsync(u => u.JoueurId == j.Id);
        if (await ctx.Utilisateurs.AnyAsync(u => u.Email == j.Email && (compte == null || u.Id != compte.Id)))
            return "Cet e-mail est déjà utilisé par un autre compte.";
        if (compte is not null) compte.Email = j.Email!; // le joueur se connecte avec l'e-mail de sa fiche
        if (j.Id == 0)
        {
            j.VisibleRecruteurs = true; // actif par défaut ; seul l'admin peut le désactiver
            ctx.Joueurs.Add(j);
        }
        else
        {
            var existant = await ctx.Joueurs.FindAsync(j.Id);
            if (existant is null) return "Joueur introuvable.";
            if (!Droits.PeutModifierJoueur(moi, existant)) return "Tu ne peux modifier que les joueurs de ton club.";
            j.VisibleRecruteurs = existant.VisibleRecruteurs;
            ctx.Entry(existant).CurrentValues.SetValues(j);
            j = existant;
        }
        // Le compte du joueur est créé automatiquement (mot de passe par défaut à changer à la première connexion).
        if (compte is null) await ComptesJoueurs.CreerSiAbsentAsync(ctx, j);
        await ctx.SaveChangesAsync();
        return null;
    }

    /// <summary>Admin : active ou désactive un joueur (désactivé = invisible pour les recruteurs et les autres clubs).</summary>
    public async Task<string?> ActiverAsync(int id, bool actif, Utilisateur moi)
    {
        if (!Droits.PeutActiverJoueur(moi)) return "Seul l'administrateur peut activer ou désactiver un joueur.";
        await using var ctx = db();
        var j = await ctx.Joueurs.FindAsync(id);
        if (j is null) return "Joueur introuvable.";
        j.VisibleRecruteurs = actif;
        await ctx.SaveChangesAsync();
        return null;
    }

    public async Task<string?> SupprimerAsync(int id, Utilisateur moi)
    {
        await using var ctx = db();
        var j = await ctx.Joueurs.FindAsync(id);
        if (j is null) return "Joueur introuvable.";
        if (moi.Role != Role.Club || !Droits.PeutModifierJoueur(moi, j)) return "Tu ne peux supprimer que les joueurs de ton club.";
        foreach (var u in ctx.Utilisateurs.Where(u => u.JoueurId == id)) u.JoueurId = null;
        foreach (var e in ctx.Evenements.Where(e => e.JoueurId == id)) e.JoueurId = null; // la chronologie du match reste juste
        ctx.Joueurs.Remove(j);
        await ctx.SaveChangesAsync();
        return null;
    }

    // ----- Tests physiques -----

    public async Task<string?> AjouterTestAsync(TestPhysique t, Utilisateur moi)
    {
        await using var ctx = db();
        var j = await ctx.Joueurs.FindAsync(t.JoueurId);
        if (j is null) return "Joueur introuvable.";
        if (!Droits.PeutModifierJoueur(moi, j)) return "Seul le club du joueur peut saisir ses tests.";
        if (t.Valeur <= 0) return "La valeur du test doit être positive.";
        if (t.Date > DateOnly.FromDateTime(DateTime.Today)) return "La date du test ne peut pas être dans le futur.";
        t.DeclareParJoueur = moi.Role == Role.Joueur;
        ctx.Tests.Add(t);
        await ctx.SaveChangesAsync();
        return null;
    }

    public async Task<string?> SupprimerTestAsync(int testId, Utilisateur moi)
    {
        await using var ctx = db();
        var t = await ctx.Tests.Include(x => x.Joueur).FirstOrDefaultAsync(x => x.Id == testId);
        if (t is null) return "Test introuvable.";
        if (!Droits.PeutModifierJoueur(moi, t.Joueur!)) return "Seul le club du joueur peut supprimer ce test.";
        ctx.Tests.Remove(t);
        await ctx.SaveChangesAsync();
        return null;
    }
}
