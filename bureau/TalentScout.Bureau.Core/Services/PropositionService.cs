using Microsoft.EntityFrameworkCore;
using TalentScout.Bureau.Core.Data;
using TalentScout.Bureau.Core.Models;

namespace TalentScout.Bureau.Core.Services;

public sealed record LigneProposition(int Id, int JoueurId, string Joueur, string ClubJoueur, string Expediteur, TypeProposition Type,
    string Message, StatutProposition Statut, string? Reponse, DateTime EnvoyeeLe, bool Signalee)
{
    public string StatutTexte => Statut switch { StatutProposition.Acceptee => "✔ Acceptée", StatutProposition.Refusee => "✖ Refusée", _ => "En attente" };
    public string TypeTexte => Type switch { TypeProposition.Essai => "Essai", TypeProposition.Pret => "Prêt", TypeProposition.Transfert => "Transfert", _ => "Prise de contact" };
}

public sealed record LigneFavori(int Id, int JoueurId, string Joueur, string Club, string Poste, int Age, string? NotePrivee);

/// <summary>Propositions de recrutement (club ou recruteur → joueur), favoris et notes privées des recruteurs.</summary>
public sealed class PropositionService(Func<AppDbContext> db)
{
    public static string NomExpediteur(Utilisateur u) =>
        $"{u.Nom} — " + (u.Role == Role.Club ? u.Club?.Nom : u.Club?.Nom ?? u.Organisation ?? "Recruteur indépendant");

    private static IQueryable<Proposition> Avec(AppDbContext ctx) =>
        ctx.Propositions.Include(p => p.Joueur).ThenInclude(j => j!.Club).Include(p => p.Expediteur).ThenInclude(u => u!.Club);

    private static List<LigneProposition> Lignes(IEnumerable<Proposition> l) => l.OrderByDescending(p => p.EnvoyeeLe).Select(p =>
        new LigneProposition(p.Id, p.JoueurId, p.Joueur!.NomComplet, p.Joueur.Club?.Nom ?? "Sans club", NomExpediteur(p.Expediteur!),
            p.Type, p.Message, p.Statut, p.Reponse, p.EnvoyeeLe.ToLocalTime(), p.Signalee)).ToList();

    public async Task<string?> EnvoyerAsync(Proposition p, Utilisateur moi)
    {
        if (string.IsNullOrWhiteSpace(p.Message) || p.Message.Trim().Length < 10) return "Écris un message d'au moins 10 caractères.";
        await using var ctx = db();
        var j = await ctx.Joueurs.FindAsync(p.JoueurId);
        if (j is null) return "Joueur introuvable.";
        if (!Droits.PeutProposer(moi, j)) return "Tu ne peux pas envoyer de proposition à ce joueur.";
        if (await ctx.Propositions.AnyAsync(x => x.JoueurId == p.JoueurId && x.ExpediteurId == moi.Id && x.Type == p.Type && x.Statut == StatutProposition.EnAttente))
            return "Tu as déjà une proposition de ce type en attente pour ce joueur.";
        p.ExpediteurId = moi.Id; p.Expediteur = null; p.Joueur = null;
        p.Statut = StatutProposition.EnAttente; p.Message = p.Message.Trim(); p.EnvoyeeLe = DateTime.UtcNow;
        ctx.Propositions.Add(p);
        await ctx.SaveChangesAsync();
        return null;
    }

    /// <summary>Adresses e-mail pour contacter un joueur : son compte (ou l'e-mail saisi par son club) et le staff de son club.</summary>
    public async Task<List<string>> EmailsPourJoueurAsync(int joueurId)
    {
        await using var ctx = db();
        var j = await ctx.Joueurs.FindAsync(joueurId);
        if (j is null) return [];
        var emails = await ctx.Utilisateurs.Where(u => u.Actif && (u.JoueurId == joueurId || (u.Role == Role.Club && j.ClubId != null && u.ClubId == j.ClubId)))
            .OrderBy(u => u.Role).Select(u => u.Email).ToListAsync();
        if (!string.IsNullOrWhiteSpace(j.Email)) emails.Insert(0, j.Email);
        return emails.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>Adresse de l'expéditeur d'une proposition (pour que le joueur lui réponde par e-mail).</summary>
    public async Task<string?> EmailExpediteurAsync(int propositionId)
    {
        await using var ctx = db();
        return await ctx.Propositions.Where(p => p.Id == propositionId).Select(p => p.Expediteur!.Email).FirstOrDefaultAsync();
    }

    /// <summary>Lien qui ouvre Gmail dans le navigateur, avec destinataires, objet et message déjà remplis.</summary>
    public static string Gmail(IEnumerable<string> destinataires, string sujet, string corps) =>
        "https://mail.google.com/mail/?view=cm&fs=1" +
        $"&to={Uri.EscapeDataString(string.Join(",", destinataires.Select(d => d.Trim())))}&su={Uri.EscapeDataString(sujet)}&body={Uri.EscapeDataString(corps)}";

    /// <summary>Lien mailto: (messagerie installée sur le PC), en secours.</summary>
    public static string Mailto(IEnumerable<string> destinataires, string sujet, string corps) =>
        $"mailto:{string.Join(",", destinataires.Select(d => d.Trim()))}?subject={Uri.EscapeDataString(sujet)}&body={Uri.EscapeDataString(corps)}";

    /// <summary>Joueur : propositions reçues. Club : celles reçues par ses joueurs. Recruteur : celles qu'il a envoyées.</summary>
    public async Task<List<LigneProposition>> RecuesParJoueurAsync(int joueurId)
    {
        await using var ctx = db();
        return Lignes(await Avec(ctx).Where(p => p.JoueurId == joueurId).ToListAsync());
    }

    public async Task<List<LigneProposition>> EnvoyeesAsync(int utilisateurId)
    {
        await using var ctx = db();
        return Lignes(await Avec(ctx).Where(p => p.ExpediteurId == utilisateurId).ToListAsync());
    }

    public async Task<List<LigneProposition>> RecuesParLeClubAsync(int clubId)
    {
        await using var ctx = db();
        return Lignes(await Avec(ctx).Where(p => p.Joueur!.ClubId == clubId).ToListAsync());
    }

    public async Task<int> EnAttenteAsync(int joueurId)
    {
        await using var ctx = db();
        return await ctx.Propositions.CountAsync(p => p.JoueurId == joueurId && p.Statut == StatutProposition.EnAttente);
    }

    public async Task<string?> RepondreAsync(int id, bool accepte, string? reponse, Utilisateur moi)
    {
        await using var ctx = db();
        var p = await ctx.Propositions.FindAsync(id);
        if (p is null) return "Proposition introuvable.";
        if (!Droits.PeutRepondreProposition(moi, p)) return "Seul le joueur concerné peut répondre.";
        if (p.Statut != StatutProposition.EnAttente) return "Tu as déjà répondu à cette proposition.";
        p.Statut = accepte ? StatutProposition.Acceptee : StatutProposition.Refusee;
        p.Reponse = string.IsNullOrWhiteSpace(reponse) ? null : reponse.Trim();
        p.RepondueLe = DateTime.UtcNow;
        await ctx.SaveChangesAsync();
        return null;
    }

    // ----- Modération -----

    public async Task<string?> SignalerAsync(int id, Utilisateur moi)
    {
        await using var ctx = db();
        var p = await ctx.Propositions.FindAsync(id);
        if (p is null || !Droits.PeutRepondreProposition(moi, p)) return "Signalement impossible.";
        p.Signalee = true;
        await ctx.SaveChangesAsync();
        return null;
    }

    public async Task<List<LigneProposition>> SignaleesAsync()
    {
        await using var ctx = db();
        return Lignes(await Avec(ctx).Where(p => p.Signalee).ToListAsync());
    }

    /// <summary>Admin : supprime la proposition, ou la garde en retirant le signalement.</summary>
    public async Task<string?> ModererAsync(int id, bool supprimer, Utilisateur moi)
    {
        if (moi.Role != Role.Admin) return "Réservé à l'administrateur.";
        await using var ctx = db();
        var p = await ctx.Propositions.FindAsync(id);
        if (p is null) return "Proposition introuvable.";
        if (supprimer) ctx.Propositions.Remove(p); else p.Signalee = false;
        await ctx.SaveChangesAsync();
        return null;
    }

    // ----- Favoris et notes privées (recruteur) -----

    public async Task<List<LigneFavori>> FavorisAsync(int recruteurId)
    {
        await using var ctx = db();
        var l = await ctx.Favoris.Include(f => f.Joueur).ThenInclude(j => j!.Club).Where(f => f.RecruteurId == recruteurId).ToListAsync();
        return l.Where(f => f.Joueur!.VisibleRecruteurs).OrderBy(f => f.Joueur!.Nom)
            .Select(f => new LigneFavori(f.Id, f.JoueurId, f.Joueur!.NomComplet, f.Joueur.Club?.Nom ?? "Sans club", f.Joueur.Poste, f.Joueur.Age, f.NotePrivee)).ToList();
    }

    public async Task<bool> EstFavoriAsync(int recruteurId, int joueurId)
    {
        await using var ctx = db();
        return await ctx.Favoris.AnyAsync(f => f.RecruteurId == recruteurId && f.JoueurId == joueurId);
    }

    /// <summary>Ajoute ou retire des favoris ; renvoie le nouvel état.</summary>
    public async Task<bool> BasculerFavoriAsync(int recruteurId, int joueurId)
    {
        await using var ctx = db();
        var f = await ctx.Favoris.FirstOrDefaultAsync(x => x.RecruteurId == recruteurId && x.JoueurId == joueurId);
        if (f is null) ctx.Favoris.Add(new Favori { RecruteurId = recruteurId, JoueurId = joueurId });
        else ctx.Favoris.Remove(f);
        await ctx.SaveChangesAsync();
        return f is null;
    }

    public async Task EnregistrerNoteAsync(int favoriId, int recruteurId, string? note)
    {
        await using var ctx = db();
        var f = await ctx.Favoris.FirstOrDefaultAsync(x => x.Id == favoriId && x.RecruteurId == recruteurId);
        if (f is null) return;
        f.NotePrivee = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        await ctx.SaveChangesAsync();
    }
}
