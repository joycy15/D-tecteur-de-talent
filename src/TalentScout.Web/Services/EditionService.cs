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
    /// <summary>Renseigné quand le joueur est ajouté à un match qui existe déjà (match partagé avec d'autres joueurs).</summary>
    public int? MatchId { get; set; }
    /// <summary>Faux : le joueur n'a pas joué, le match n'apparaît pas dans sa liste.</summary>
    public bool Joue { get; set; } = true;
    public string MotifCartons { get; set; } = "";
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
    /// <summary>Nombre d'autres joueurs rattachés au même match (information, en modification).</summary>
    public int AutresJoueurs { get; set; }
}

public sealed record MatchResume(int Id, DateOnly Date, string Adversaire, string Competition, int ButsEquipe, int ButsAdversaire, int NbJoueurs);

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
        if (f.MatchId is null)
        {
            if (string.IsNullOrWhiteSpace(f.Adversaire)) return "Renseignez l'adversaire.";
            if (f.Adversaire.Trim().Length > 80 || (f.Competition ?? "").Length > 80) return "Adversaire et compétition : 80 caractères maximum.";
            if (f.Date > aujourdhui || f.Date < new DateOnly(2000, 1, 1)) return "La date du match ne peut pas être dans le futur.";
            if (f.ButsEquipe is < 0 or > 30 || f.ButsAdversaire is < 0 or > 30) return "Score du match : entre 0 et 30 buts.";
        }
        if (!f.Joue) return null;
        if (f.Minutes is < 1 or > 130) return "Minutes jouées : entre 1 et 130 (décochez « a joué » s'il n'était pas sur le terrain).";
        if (f.Buts is < 0 or > 15 || f.PassesDecisives is < 0 or > 15) return "Buts et passes décisives : entre 0 et 15.";
        if (f.MatchId is null && f.Buts > f.ButsEquipe) return "Le joueur ne peut pas marquer plus de buts que son équipe.";
        if (f.PassesCles is < 0 or > 30 || f.TaclesGagnes is < 0 or > 30 || f.Interceptions is < 0 or > 30) return "Passes clés, tacles et interceptions : entre 0 et 30.";
        if (f.CartonsJaunes is < 0 or > 2) return "Cartons jaunes : entre 0 et 2.";
        if (f.CartonsRouges is < 0 or > 1) return "Cartons rouges : 0 ou 1.";
        if ((f.MotifCartons ?? "").Trim().Length > 200) return "Le motif des cartons ne peut pas dépasser 200 caractères.";
        if (f.CartonsJaunes + f.CartonsRouges > 0 && string.IsNullOrWhiteSpace(f.MotifCartons)) return "Indiquez le motif du ou des cartons.";
        if (f.Note is < 0 or > 10) return "La note est comprise entre 0 et 10.";
        return null;
    }

    private static void Remplir(PerformanceMatch p, MatchForm f)
    {
        p.Minutes = f.Minutes; p.Buts = f.Buts; p.PassesDecisives = f.PassesDecisives; p.PassesCles = f.PassesCles;
        p.TaclesGagnes = f.TaclesGagnes; p.Interceptions = f.Interceptions;
        p.CartonsJaunes = f.CartonsJaunes; p.CartonsRouges = f.CartonsRouges;
        p.MotifCartons = f.CartonsJaunes + f.CartonsRouges > 0 ? (f.MotifCartons ?? "").Trim() : "";
        p.Note = Math.Round(f.Note, 1);
    }

    /// <summary>Matchs déjà enregistrés auxquels ce joueur n'est pas encore rattaché.</summary>
    public async Task<IReadOnlyList<MatchResume>> MatchsDisponiblesAsync(int joueurId)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Matchs.AsNoTracking().Where(m => !m.Performances.Any(p => p.JoueurId == joueurId))
            .OrderByDescending(m => m.Date)
            .Select(m => new MatchResume(m.Id, m.Date, m.Adversaire, m.Competition, m.ButsEquipe, m.ButsAdversaire, m.Performances.Count))
            .ToListAsync();
    }

    /// <summary>Ajoute un match au joueur : un nouveau match, ou un match existant (partagé avec d'autres joueurs).</summary>
    public async Task<(bool Ok, string Message)> AjouterMatchAsync(int joueurId, MatchForm f, ClaimsPrincipal user)
    {
        if (Valider(f, DateOnly.FromDateTime(DateTime.Today)) is { } erreur) return (false, erreur);
        await using var db = await factory.CreateDbContextAsync();
        var j = await db.Joueurs.FirstOrDefaultAsync(x => x.Id == joueurId);
        if (j is null || !Droits.PeutModifier(user, j)) return (false, "Vous ne pouvez pas ajouter de match à ce joueur.");

        Match match;
        if (f.MatchId is { } matchId)
        {
            match = await db.Matchs.Include(m => m.Performances).FirstOrDefaultAsync(m => m.Id == matchId)
                ?? throw new InvalidOperationException("Match introuvable.");
            if (match.Performances.Any(p => p.JoueurId == joueurId)) return (false, "Ce joueur est déjà rattaché à ce match.");
            if (!f.Joue) return (true, "Noté : il n'a pas joué ce match, il n'apparaît donc pas dans sa liste.");
            if (match.Performances.Sum(p => p.Buts) + f.Buts > match.ButsEquipe)
                return (false, $"Les buts des joueurs dépassent le score de l'équipe ({match.ButsEquipe}) pour ce match.");
        }
        else
        {
            if (!f.Joue) return (false, "Un nouveau match n'est enregistré que pour un joueur qui l'a joué.");
            match = new Match
            {
                Date = f.Date, Adversaire = f.Adversaire.Trim(), Competition = (f.Competition ?? "").Trim(),
                Domicile = f.Domicile, ButsEquipe = f.ButsEquipe, ButsAdversaire = f.ButsAdversaire,
            };
            db.Matchs.Add(match);
        }
        var perf = new PerformanceMatch { Joueur = j, Match = match };
        Remplir(perf, f);
        db.Performances.Add(perf);
        await db.SaveChangesAsync();
        return (true, "Match enregistré.");
    }

    public async Task<MatchForm?> ParticipationAsync(int performanceId, ClaimsPrincipal user)
    {
        await using var db = await factory.CreateDbContextAsync();
        var p = await db.Performances.Include(x => x.Joueur).Include(x => x.Match).ThenInclude(m => m!.Performances)
            .FirstOrDefaultAsync(x => x.Id == performanceId);
        if (p?.Joueur is null || p.Match is null || !Droits.PeutModifier(user, p.Joueur)) return null;
        var m = p.Match;
        return new MatchForm
        {
            MatchId = m.Id, Date = m.Date, Adversaire = m.Adversaire, Competition = m.Competition, Domicile = m.Domicile,
            ButsEquipe = m.ButsEquipe, ButsAdversaire = m.ButsAdversaire, Joue = true,
            Minutes = p.Minutes, Buts = p.Buts, PassesDecisives = p.PassesDecisives, PassesCles = p.PassesCles,
            TaclesGagnes = p.TaclesGagnes, Interceptions = p.Interceptions, CartonsJaunes = p.CartonsJaunes,
            CartonsRouges = p.CartonsRouges, MotifCartons = p.MotifCartons, Note = p.Note,
            AutresJoueurs = m.Performances.Count - 1,
        };
    }

    /// <summary>Modifie la participation d'un joueur. Les infos du match lui-même ne changent que s'il est seul dedans.</summary>
    public async Task<(bool Ok, string Message)> ModifierParticipationAsync(int performanceId, MatchForm f, ClaimsPrincipal user)
    {
        await using var db = await factory.CreateDbContextAsync();
        var p = await db.Performances.Include(x => x.Joueur).Include(x => x.Match).ThenInclude(m => m!.Performances)
            .FirstOrDefaultAsync(x => x.Id == performanceId);
        if (p?.Joueur is null || p.Match is null || !Droits.PeutModifier(user, p.Joueur)) return (false, "Vous ne pouvez pas modifier ce match.");
        var seul = p.Match.Performances.Count == 1;
        var verifie = new MatchForm { MatchId = seul ? null : p.MatchId };
        if (seul) { verifie.Adversaire = f.Adversaire; verifie.Competition = f.Competition; verifie.Date = f.Date; verifie.ButsEquipe = f.ButsEquipe; verifie.ButsAdversaire = f.ButsAdversaire; }
        f.MatchId = verifie.MatchId; // la validation dépend du cas
        if (Valider(f, DateOnly.FromDateTime(DateTime.Today)) is { } erreur) return (false, erreur);

        if (!f.Joue)
        {
            await SupprimerMatchAsync(performanceId, user);
            return (true, "Le joueur n'a pas joué ce match : il a été retiré de sa liste.");
        }
        if (p.Match.Performances.Where(x => x.Id != p.Id).Sum(x => x.Buts) + f.Buts > (seul ? f.ButsEquipe : p.Match.ButsEquipe))
            return (false, "Les buts des joueurs dépassent le score de l'équipe pour ce match.");
        if (seul)
        {
            p.Match.Date = f.Date; p.Match.Adversaire = f.Adversaire.Trim(); p.Match.Competition = (f.Competition ?? "").Trim();
            p.Match.Domicile = f.Domicile; p.Match.ButsEquipe = f.ButsEquipe; p.Match.ButsAdversaire = f.ButsAdversaire;
        }
        Remplir(p, f);
        await db.SaveChangesAsync();
        return (true, "Match modifié.");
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
