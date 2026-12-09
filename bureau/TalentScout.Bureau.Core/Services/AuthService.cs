using Microsoft.EntityFrameworkCore;
using TalentScout.Bureau.Core.Data;
using TalentScout.Bureau.Core.Models;

namespace TalentScout.Bureau.Core.Services;

public sealed record DemandeInscription(
    Role Role, string Nom, string Email, string MotDePasse,
    string? NomClub = null, string? VilleClub = null, string? Championnat = null,
    int? ClubRecruteurId = null, string? Organisation = null,
    DateOnly? DateNaissance = null, string? Poste = null);

public sealed record Resultat<T>(T? Valeur, string? Erreur)
{
    public bool Ok => Erreur is null;
    public static Resultat<T> Reussite(T valeur) => new(valeur, null);
    public static Resultat<T> Echec(string erreur) => new(default, erreur);
}

public sealed class AuthService(Func<AppDbContext> db)
{
    public async Task<Resultat<Utilisateur>> ConnexionAsync(string email, string motDePasse)
    {
        await using var ctx = db();
        var cle = Normaliser(email);
        var u = await ctx.Utilisateurs.Include(x => x.Club).Include(x => x.Joueur)
            .FirstOrDefaultAsync(x => x.Email == cle);
        if (u is null || !MotDePasse.Verifier(motDePasse, u.HashMotDePasse))
            return Resultat<Utilisateur>.Echec("E-mail ou mot de passe incorrect.");
        if (!u.Actif)
            return Resultat<Utilisateur>.Echec("Ce compte a été désactivé par l'administrateur.");
        if (!u.Valide)
            return Resultat<Utilisateur>.Echec("Compte en attente de validation par l'administrateur.");
        return Resultat<Utilisateur>.Reussite(u);
    }

    public async Task<Resultat<Utilisateur>> InscriptionAsync(DemandeInscription d)
    {
        if (d.Role == Role.Admin) return Resultat<Utilisateur>.Echec("Un compte admin ne peut pas être créé ici.");
        if (string.IsNullOrWhiteSpace(d.Nom)) return Resultat<Utilisateur>.Echec("Le nom est obligatoire.");
        var email = Normaliser(d.Email);
        if (!email.Contains('@') || !email.Contains('.')) return Resultat<Utilisateur>.Echec("Adresse e-mail invalide.");
        if (MotDePasse.ErreurRobustesse(d.MotDePasse) is { } err) return Resultat<Utilisateur>.Echec(err);

        await using var ctx = db();
        if (await ctx.Utilisateurs.FirstOrDefaultAsync(u => u.Email == email) is { } existant)
            return Resultat<Utilisateur>.Echec(existant.Role == Role.Joueur && existant.DoitChangerMotDePasse
                ? $"Ton club t'a déjà créé un compte : connecte-toi avec cet e-mail et le mot de passe par défaut « {ComptesJoueurs.MotDePasseParDefaut} », puis choisis le tien."
                : "Un compte existe déjà avec cet e-mail.");

        var u = new Utilisateur { Email = email, Nom = d.Nom.Trim(), Role = d.Role, HashMotDePasse = MotDePasse.Hacher(d.MotDePasse) };
        switch (d.Role)
        {
            case Role.Joueur:
                // Si son club l'a déjà inscrit, le compte est relié à cette fiche (même e-mail).
                // Sinon, le joueur crée lui-même sa fiche, sans club (joueur libre).
                var fiche = await ctx.Joueurs.FirstOrDefaultAsync(j => j.Email != null && j.Email.ToLower() == email);
                if (fiche is null)
                {
                    var (prenom, nom) = SeparerNom(d.Nom);
                    fiche = new Joueur
                    {
                        Prenom = prenom, Nom = nom, Email = email, Poste = d.Poste ?? "",
                        DateNaissance = d.DateNaissance ?? default, VisibleRecruteurs = true,
                    };
                    if (d.DateNaissance is null) return Resultat<Utilisateur>.Echec("Indique ta date de naissance.");
                    if (JoueurService.Verifier(fiche) is { } erreurFiche) return Resultat<Utilisateur>.Echec(erreurFiche);
                    u.Joueur = fiche;
                }
                else
                {
                    if (await ctx.Utilisateurs.AnyAsync(x => x.JoueurId == fiche.Id))
                        return Resultat<Utilisateur>.Echec("Cette fiche joueur a déjà un compte.");
                    u.JoueurId = fiche.Id;
                    u.ClubId = fiche.ClubId;
                }
                u.Valide = true;
                break;
            case Role.Club:
                if (string.IsNullOrWhiteSpace(d.NomClub)) return Resultat<Utilisateur>.Echec("Le nom du club est obligatoire.");
                var nomClub = d.NomClub.Trim();
                if (await ctx.Clubs.AnyAsync(c => c.Nom.ToLower() == nomClub.ToLower()))
                    return Resultat<Utilisateur>.Echec("Ce club existe déjà : demande à son responsable de te créer un accès.");
                u.Club = new Club { Nom = nomClub, Ville = d.VilleClub?.Trim() ?? "", Championnat = d.Championnat?.Trim() ?? "" };
                break;
            case Role.Recruteur:
                u.ClubId = d.ClubRecruteurId;
                u.Organisation = string.IsNullOrWhiteSpace(d.Organisation) ? null : d.Organisation.Trim();
                break;
        }
        ctx.Utilisateurs.Add(u);
        await ctx.SaveChangesAsync();
        return Resultat<Utilisateur>.Reussite(u);
    }

    public async Task<string?> ChangerMotDePasseAsync(int utilisateurId, string ancien, string nouveau)
    {
        if (MotDePasse.ErreurRobustesse(nouveau) is { } err) return err;
        await using var ctx = db();
        var u = await ctx.Utilisateurs.FindAsync(utilisateurId);
        if (u is null || !MotDePasse.Verifier(ancien, u.HashMotDePasse)) return "Ancien mot de passe incorrect.";
        u.HashMotDePasse = MotDePasse.Hacher(nouveau);
        u.DoitChangerMotDePasse = false;
        await ctx.SaveChangesAsync();
        return null;
    }

    /// <summary>Première connexion d'un joueur créé par son club : il remplace le mot de passe par défaut par le sien.</summary>
    public async Task<string?> DefinirMotDePasseAsync(int utilisateurId, string nouveau, string confirmation)
    {
        if (nouveau != confirmation) return "Les deux mots de passe ne sont pas identiques.";
        if (nouveau == ComptesJoueurs.MotDePasseParDefaut) return "Choisis un mot de passe différent du mot de passe par défaut.";
        if (MotDePasse.ErreurRobustesse(nouveau) is { } err) return err;
        await using var ctx = db();
        var u = await ctx.Utilisateurs.FindAsync(utilisateurId);
        if (u is null) return "Compte introuvable.";
        u.HashMotDePasse = MotDePasse.Hacher(nouveau);
        u.DoitChangerMotDePasse = false;
        await ctx.SaveChangesAsync();
        return null;
    }

    /// <summary>Clubs validés ; les adversaires hors application ne sont inclus que pour les matchs.</summary>
    public async Task<List<Club>> ClubsValidesAsync(bool avecHorsAppli = false)
    {
        await using var ctx = db();
        return await ctx.Clubs.Where(c => c.Valide && (avecHorsAppli || !c.HorsAppli)).OrderBy(c => c.Nom).ToListAsync();
    }

    public static string Normaliser(string email) => email.Trim().ToLowerInvariant();

    /// <summary>« Prénom Nom de famille » : le premier mot est le prénom, le reste le nom .</summary>
    public static (string Prenom, string Nom) SeparerNom(string nomComplet)
    {
        var mots = nomComplet.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return mots.Length switch
        {
            0 => ("", ""),
            1 => (mots[0], ""),
            _ => (mots[0], string.Join(' ', mots[1..])),
        };
    }
}
