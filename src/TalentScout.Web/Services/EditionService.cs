using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using TalentScout.Web.Data;
using TalentScout.Web.Models;

namespace TalentScout.Web.Services;

public sealed class JoueurForm
{
    public string Prenom { get; set; } = "";
    public string Nom { get; set; } = "";
    public DateOnly DateNaissance { get; set; } = new(2009, 1, 1);
    public Poste Poste { get; set; } = Poste.Milieu;
    public string PiedFort { get; set; } = "Droit";
    public string Ville { get; set; } = "";
    public string Club { get; set; } = "";
}

public sealed class MatchForm
{
    public DateOnly Date { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public string Adversaire { get; set; } = "";
    public string Competition { get; set; } = "Championnat";
    public bool Domicile { get; set; } = true;
    public int ButsEquipe { get; set; }
    public int ButsAdversaire { get; set; }
    public int Minutes { get; set; } = 90;
    public int Buts { get; set; }
    public int PassesDecisives { get; set; }
    public int PassesCles { get; set; }
    public int TaclesGagnes { get; set; }
    public int Interceptions { get; set; }
    public int CartonsJaunes { get; set; }
    public int CartonsRouges { get; set; }
    public double Note { get; set; } = 6;
}

/// <summary>Création et modification des joueurs et de leurs matchs, avec contrôle des droits et des valeurs.</summary>
public sealed class EditionService(IDbContextFactory<ApplicationDbContext> factory, NotificationService notifications)
{
    public static readonly string[] Pieds = ["Droit", "Gauche", "Les deux"];

    public async Task<bool> PeutModifierAsync(ClaimsPrincipal user, int joueurId)
    {
        await using var db = await factory.CreateDbContextAsync();
        var j = await db.Joueurs.AsNoTracking().FirstOrDefaultAsync(x => x.Id == joueurId);
        return j is not null && Droits.PeutModifier(user, j);
    }

    public async Task<JoueurForm?> FormulaireAsync(int id, ClaimsPrincipal user)
    {
        await using var db = await factory.CreateDbContextAsync();
        var j = await db.Joueurs.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (j is null || !Droits.PeutModifier(user, j)) return null;
        return new JoueurForm { Prenom = j.Prenom, Nom = j.Nom, DateNaissance = j.DateNaissance, Poste = j.Poste, PiedFort = j.PiedFort, Ville = j.Ville, Club = j.Club };
    }

    public static string? Valider(JoueurForm f, DateOnly aujourdhui)
    {
        if (string.IsNullOrWhiteSpace(f.Prenom) || string.IsNullOrWhiteSpace(f.Nom)) return "Renseignez le prénom et le nom.";
        if (f.Prenom.Trim().Length > 60 || f.Nom.Trim().Length > 60) return "Le prénom et le nom ne peuvent pas dépasser 60 caractères.";
        if (string.IsNullOrWhiteSpace(f.Ville)) return "Renseignez la ville.";
        if (f.DateNaissance > aujourdhui.AddYears(-8) || f.DateNaissance < aujourdhui.AddYears(-45)) return "Date de naissance invalide (entre 8 et 45 ans).";
        if (!Pieds.Contains(f.PiedFort)) return "Pied fort invalide.";
        return null;
    }

    /// <summary>Crée (id = null) ou modifie un joueur. Renvoie son id, ou une erreur.</summary>
    public async Task<(int? Id, string? Erreur)> EnregistrerAsync(int? id, JoueurForm f, ClaimsPrincipal user)
    {
        if (Valider(f, DateOnly.FromDateTime(DateTime.Today)) is { } erreur) return (null, erreur);
        await using var db = await factory.CreateDbContextAsync();
        Joueur? j;
        if (id is null)
        {
            if (!Droits.PeutSuivre(user)) return (null, "Seuls les recruteurs et les administrateurs peuvent créer un joueur.");
            j = new Joueur { CreeParId = Droits.Id(user) };
            db.Joueurs.Add(j);
        }
        else
        {
            j = await db.Joueurs.FirstOrDefaultAsync(x => x.Id == id);
            if (j is null || !Droits.PeutModifier(user, j)) return (null, "Vous ne pouvez pas modifier cette fiche.");
        }
        j.Prenom = f.Prenom.Trim(); j.Nom = f.Nom.Trim(); j.DateNaissance = f.DateNaissance; j.Poste = f.Poste;
        j.PiedFort = f.PiedFort; j.Ville = f.Ville.Trim(); j.Club = (f.Club ?? "").Trim();
        await db.SaveChangesAsync();
        return (j.Id, null);
    }

    public static string? Valider(MatchForm f, DateOnly aujourdhui)
    {
        if (string.IsNullOrWhiteSpace(f.Adversaire)) return "Renseignez l'adversaire.";
        if (f.Adversaire.Trim().Length > 80 || (f.Competition ?? "").Length > 80) return "Adversaire et compétition : 80 caractères maximum.";
        if (f.Date > aujourdhui || f.Date < new DateOnly(2000, 1, 1)) return "La date du match ne peut pas être dans le futur.";
        if (f.Minutes is < 0 or > 130) return "Minutes jouées : entre 0 et 130.";
        if (f.ButsEquipe is < 0 or > 30 || f.ButsAdversaire is < 0 or > 30) return "Score du match : entre 0 et 30 buts.";
        if (f.Buts is < 0 or > 15 || f.PassesDecisives is < 0 or > 15) return "Buts et passes décisives : entre 0 et 15.";
        if (f.Buts > f.ButsEquipe) return "Le joueur ne peut pas marquer plus de buts que son équipe.";
        if (f.PassesCles is < 0 or > 30 || f.TaclesGagnes is < 0 or > 30 || f.Interceptions is < 0 or > 30) return "Passes clés, tacles et interceptions : entre 0 et 30.";
        if (f.CartonsJaunes is < 0 or > 2) return "Cartons jaunes : entre 0 et 2.";
        if (f.CartonsRouges is < 0 or > 1) return "Cartons rouges : 0 ou 1.";
        if (f.Minutes == 0 && (f.Buts > 0 || f.PassesDecisives > 0)) return "Un joueur qui n'a pas joué n'a ni but ni passe décisive.";
        if (f.Note is < 0 or > 10) return "La note est comprise entre 0 et 10.";
        return null;
    }

    public async Task<(bool Ok, string Message)> AjouterMatchAsync(int joueurId, MatchForm f, ClaimsPrincipal user)
    {
        if (Valider(f, DateOnly.FromDateTime(DateTime.Today)) is { } erreur) return (false, erreur);
        await using var db = await factory.CreateDbContextAsync();
        var j = await db.Joueurs.FirstOrDefaultAsync(x => x.Id == joueurId);
        if (j is null || !Droits.PeutModifier(user, j)) return (false, "Vous ne pouvez pas ajouter de match à ce joueur.");

        var match = new Match
        {
            Date = f.Date, Adversaire = f.Adversaire.Trim(), Competition = (f.Competition ?? "").Trim(),
            Domicile = f.Domicile, ButsEquipe = f.ButsEquipe, ButsAdversaire = f.ButsAdversaire,
        };
        db.Matchs.Add(match);
        db.Performances.Add(new PerformanceMatch
        {
            Joueur = j, Match = match, Minutes = f.Minutes, Buts = f.Buts, PassesDecisives = f.PassesDecisives,
            PassesCles = f.PassesCles, TaclesGagnes = f.TaclesGagnes, Interceptions = f.Interceptions,
            CartonsJaunes = f.CartonsJaunes, CartonsRouges = f.CartonsRouges, Note = Math.Round(f.Note, 1),
        });
        await db.SaveChangesAsync();
        return (true, "Match enregistré.");
    }

    public async Task<bool> SupprimerMatchAsync(int performanceId, ClaimsPrincipal user)
    {
        await using var db = await factory.CreateDbContextAsync();
        var p = await db.Performances.Include(x => x.Joueur).Include(x => x.Match).FirstOrDefaultAsync(x => x.Id == performanceId);
        if (p?.Joueur is null || !Droits.PeutModifier(user, p.Joueur)) return false;
        db.Performances.Remove(p);
        if (p.Match is not null && !await db.Performances.AnyAsync(x => x.MatchId == p.MatchId && x.Id != p.Id))
            db.Matchs.Remove(p.Match);
        await db.SaveChangesAsync();
        return true;
    }

    // ----- Administrateur -----
    public async Task<bool> DefinirVerifieAsync(int joueurId, bool verifie, ClaimsPrincipal user)
    {
        if (!Droits.EstAdmin(user)) return false;
        await using var db = await factory.CreateDbContextAsync();
        var j = await db.Joueurs.FirstOrDefaultAsync(x => x.Id == joueurId);
        if (j is null) return false;
        j.Verifie = verifie;
        await db.SaveChangesAsync();
        if (verifie) await notifications.CreerAsync(j.UserId, "Votre profil a reçu le badge « vérifié ».", "mon-espace");
        return true;
    }

    /// <summary>Supprime un joueur et tout ce qui le concerne (matchs, médias, favoris, notes, demandes).</summary>
    public async Task<bool> SupprimerJoueurAsync(int joueurId, ClaimsPrincipal user)
    {
        if (!Droits.EstAdmin(user)) return false;
        await using var db = await factory.CreateDbContextAsync();
        var j = await db.Joueurs.FirstOrDefaultAsync(x => x.Id == joueurId);
        if (j is null) return false;
        db.Favoris.RemoveRange(db.Favoris.Where(x => x.JoueurId == joueurId));
        db.Notes.RemoveRange(db.Notes.Where(x => x.JoueurId == joueurId));
        db.Demandes.RemoveRange(db.Demandes.Where(x => x.JoueurId == joueurId));
        db.Medias.RemoveRange(db.Medias.Where(x => x.JoueurId == joueurId));
        db.Performances.RemoveRange(db.Performances.Where(x => x.JoueurId == joueurId));
        db.Joueurs.Remove(j);
        await db.SaveChangesAsync();
        return true;
    }
}
