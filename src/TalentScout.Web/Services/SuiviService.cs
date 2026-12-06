using Microsoft.EntityFrameworkCore;
using TalentScout.Web.Data;
using TalentScout.Web.Models;

namespace TalentScout.Web.Services;

public sealed record LigneFavori(JoueurResume Joueur, string Note, DateTime Date);

/// <summary>Favoris, notes privées et demandes de contact. Tout est filtré par utilisateur.</summary>
public sealed class SuiviService(IDbContextFactory<ApplicationDbContext> factory, JoueurService joueurs, NotificationService notifications)
{
    public async Task<bool> EstFavoriAsync(string recruteurId, int joueurId)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Favoris.AnyAsync(f => f.RecruteurId == recruteurId && f.JoueurId == joueurId);
    }

    /// <summary>Ajoute ou retire des favoris ; renvoie true si le joueur est maintenant en favori.</summary>
    public async Task<bool> BasculerFavoriAsync(string recruteurId, int joueurId)
    {
        await using var db = await factory.CreateDbContextAsync();
        var f = await db.Favoris.FirstOrDefaultAsync(x => x.RecruteurId == recruteurId && x.JoueurId == joueurId);
        if (f is not null) { db.Favoris.Remove(f); await db.SaveChangesAsync(); return false; }
        if (!await db.Joueurs.AnyAsync(j => j.Id == joueurId)) return false;
        db.Favoris.Add(new Favori { RecruteurId = recruteurId, JoueurId = joueurId });
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<string> NoteAsync(string recruteurId, int joueurId)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Notes.Where(n => n.RecruteurId == recruteurId && n.JoueurId == joueurId)
            .Select(n => n.Texte).FirstOrDefaultAsync() ?? "";
    }

    /// <summary>Enregistre la note ; un texte vide la supprime.</summary>
    public async Task EnregistrerNoteAsync(string recruteurId, int joueurId, string texte)
    {
        texte = (texte ?? "").Trim();
        if (texte.Length > 2000) texte = texte[..2000];
        await using var db = await factory.CreateDbContextAsync();
        var note = await db.Notes.FirstOrDefaultAsync(n => n.RecruteurId == recruteurId && n.JoueurId == joueurId);
        if (texte.Length == 0) { if (note is not null) db.Notes.Remove(note); }
        else if (note is null)
        {
            if (!await db.Joueurs.AnyAsync(j => j.Id == joueurId)) return;
            db.Notes.Add(new NotePrivee { RecruteurId = recruteurId, JoueurId = joueurId, Texte = texte });
        }
        else { note.Texte = texte; note.Date = DateTime.UtcNow; }
        await db.SaveChangesAsync();
    }

    public async Task<IReadOnlyList<LigneFavori>> FavorisAsync(string recruteurId)
    {
        await using var db = await factory.CreateDbContextAsync();
        var favs = await db.Favoris.AsNoTracking().Where(f => f.RecruteurId == recruteurId).OrderByDescending(f => f.Date).ToListAsync();
        var notes = await db.Notes.AsNoTracking().Where(n => n.RecruteurId == recruteurId).ToDictionaryAsync(n => n.JoueurId, n => n.Texte);
        var tous = (await joueurs.ListerAsync()).ToDictionary(j => j.Id);
        return favs.Where(f => tous.ContainsKey(f.JoueurId))
            .Select(f => new LigneFavori(tous[f.JoueurId], notes.GetValueOrDefault(f.JoueurId, ""), f.Date)).ToList();
    }

    public async Task<(bool Ok, string Message)> DemanderContactAsync(string recruteurId, int joueurId, string message)
    {
        message = (message ?? "").Trim();
        if (message.Length > 500) message = message[..500];
        await using var db = await factory.CreateDbContextAsync();
        var demandeur = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == recruteurId);
        if (demandeur is null || !demandeur.Actif) return (false, "Compte introuvable ou désactivé.");
        if (!demandeur.Valide) return (false, "Votre compte recruteur n'a pas encore été validé par l'administrateur.");
        var cible = await db.Joueurs.AsNoTracking().FirstOrDefaultAsync(j => j.Id == joueurId);
        if (cible is null) return (false, "Joueur introuvable.");
        if (await db.Demandes.AnyAsync(d => d.RecruteurId == recruteurId && d.JoueurId == joueurId && d.Statut == StatutContact.EnAttente))
            return (false, "Une demande est déjà en attente pour ce joueur.");
        db.Demandes.Add(new DemandeContact { RecruteurId = recruteurId, JoueurId = joueurId, Message = message });
        await db.SaveChangesAsync();
        await notifications.CreerAsync(cible.UserId, $"{demandeur.NomAffiche} souhaite vous contacter.", "mon-espace");
        return (true, "Demande envoyée.");
    }

    public async Task<IReadOnlyList<DemandeContact>> DemandesDuRecruteurAsync(string recruteurId)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Demandes.AsNoTracking().Include(d => d.Joueur)
            .Where(d => d.RecruteurId == recruteurId).OrderByDescending(d => d.Date).ToListAsync();
    }

    /// <summary>Administrateur : toutes les demandes de contact de la plateforme.</summary>
    public async Task<IReadOnlyList<DemandeContact>> ToutesLesDemandesAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Demandes.AsNoTracking().Include(d => d.Joueur).Include(d => d.Recruteur)
            .OrderByDescending(d => d.Date).ToListAsync();
    }

    public async Task<IReadOnlyList<DemandeContact>> DemandesDuJoueurAsync(int joueurId)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Demandes.AsNoTracking().Include(d => d.Recruteur)
            .Where(d => d.JoueurId == joueurId).OrderByDescending(d => d.Date).ToListAsync();
    }

    /// <summary>Le joueur accepte ou refuse une demande qui le concerne.</summary>
    public async Task<bool> RepondreAsync(int demandeId, int joueurId, bool accepter)
    {
        await using var db = await factory.CreateDbContextAsync();
        var d = await db.Demandes.FirstOrDefaultAsync(x => x.Id == demandeId && x.JoueurId == joueurId);
        if (d is null || d.Statut != StatutContact.EnAttente) return false;
        d.Statut = accepter ? StatutContact.Accepte : StatutContact.Refuse;
        var joueur = await db.Joueurs.AsNoTracking().FirstOrDefaultAsync(j => j.Id == joueurId);
        await db.SaveChangesAsync();
        await notifications.CreerAsync(d.RecruteurId, $"{joueur?.Prenom} {joueur?.Nom} a {(accepter ? "accepté" : "refusé")} votre demande de contact.".Replace("  ", " "), "contacts");
        return true;
    }

    public async Task<int?> JoueurIdDeUtilisateurAsync(string userId)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Joueurs.Where(j => j.UserId == userId).Select(j => (int?)j.Id).FirstOrDefaultAsync();
    }
}
