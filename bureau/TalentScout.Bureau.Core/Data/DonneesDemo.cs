using Microsoft.EntityFrameworkCore;
using TalentScout.Bureau.Core.Models;
using TalentScout.Bureau.Core.Services;

namespace TalentScout.Bureau.Core.Data;

/// <summary>
/// Crée la base (migrations) puis, si elle est vide, des données de démonstration.
/// Comptes (mot de passe Demo123!) : admin@demo.com, club@demo.com, recruteur@demo.com, joueur@demo.com.
/// </summary>
public static class DonneesDemo
{
    public const string MotDePasseDemo = "Demo123!";

    public static async Task InitialiserAsync(AppDbContext ctx)
    {
        await ctx.Database.MigrateAsync();
        if (await ctx.Utilisateurs.AnyAsync()) await CompleterEmailsAsync(ctx);
        else
        {
            Remplir(ctx);
            await ctx.SaveChangesAsync();
        }
        await ComptesJoueurs.CompleterAsync(ctx);
    }

    /// <summary>prenom.nom@domaine, sans accents ni caractères spéciaux.</summary>
    public static string EmailAuto(string prenom, string nom, string domaine)
    {
        static string Propre(string t) => new string(t.Normalize(System.Text.NormalizationForm.FormD)
            .Where(c => char.IsAsciiLetterOrDigit(c)).ToArray()).ToLowerInvariant();
        return $"{Propre(prenom)}.{Propre(nom)}@{domaine}";
    }

    /// <summary>L'e-mail est désormais obligatoire : les joueurs créés avant reçoivent celui de leur compte, sinon une adresse générée.</summary>
    public static async Task CompleterEmailsAsync(AppDbContext ctx)
    {
        var sans = await ctx.Joueurs.Where(j => j.Email == null || j.Email == "").ToListAsync();
        if (sans.Count == 0) return;
        var prises = (await ctx.Joueurs.Where(j => j.Email != null).Select(j => j.Email!).ToListAsync()).ToHashSet();
        foreach (var j in sans)
        {
            var compte = await ctx.Utilisateurs.Where(u => u.JoueurId == j.Id).Select(u => u.Email).FirstOrDefaultAsync();
            var email = compte ?? EmailAuto(j.Prenom, j.Nom, "eclosion.app");
            for (var n = 2; prises.Contains(email); n++) email = EmailAuto(j.Prenom, j.Nom + n, "eclosion.app");
            j.Email = email;
            prises.Add(email);
        }
        await ctx.SaveChangesAsync();
    }

    /// <summary>Admin : efface toute la base et recrée les données de démonstration.</summary>
    public static async Task ReinitialiserAsync(AppDbContext ctx)
    {
        await ctx.Database.EnsureDeletedAsync();
        await InitialiserAsync(ctx);
    }

    public static void Remplir(AppDbContext ctx)
    {
        var alea = new Random(42);
        var hash = MotDePasse.Hacher(MotDePasseDemo);

        Club NouveauClub(string nom, string ville) => new() { Nom = nom, Ville = ville, Championnat = "Régional U19", Valide = true };
        var clubs = new[] { NouveauClub("AS Étoile", "Lyon"), NouveauClub("FC Horizon", "Marseille"), NouveauClub("Racing Lumière", "Lille") };
        ctx.Clubs.AddRange(clubs);

        string[] prenoms = ["Yanis", "Kevin", "Moussa", "Lucas", "Ibrahim", "Noah", "Samuel", "Enzo", "Adam", "Rayan",
            "Hugo", "Junior", "Ethan", "Malik", "Théo", "Brice", "Nathan", "Axel"];
        string[] noms = ["Mbappé-Ngo", "Diallo", "Traoré", "Martin", "Kamara", "Bernard", "Eto'o", "Dubois", "Mendy", "Fofana",
            "Lefèvre", "Ndiaye", "Garcia", "Kouassi", "Petit", "Nkoulou", "Roux", "Toko"];
        string[] postes = ["Gardien", "Défenseur", "Défenseur", "Milieu", "Milieu", "Attaquant"];
        var joueurs = new List<Joueur>();
        for (var i = 0; i < 18; i++)
        {
            var club = clubs[i / 6];
            joueurs.Add(new Joueur
            {
                Club = club, Prenom = prenoms[i], Nom = noms[i], Poste = postes[i % 6],
                DateNaissance = new DateOnly(2005 + alea.Next(0, 6), alea.Next(1, 13), alea.Next(1, 28)),
                PiedFort = alea.Next(4) == 0 ? "Gauche" : "Droit", TailleCm = 165 + alea.Next(25), PoidsKg = 58 + alea.Next(25),
                Nationalite = "Française", NumeroMaillot = i % 6 + 1 + (i % 6 == 0 ? 0 : 3),
                VisibleRecruteurs = i != 5,
            });
        }
        foreach (var j in joueurs) j.Email = EmailAuto(j.Prenom, j.Nom, "demo.com");
        joueurs[3].Email = "joueur@demo.com";
        ctx.Joueurs.AddRange(joueurs);
        ctx.SaveChanges(); // les identifiants des clubs et joueurs sont connus à partir d'ici

        // Matchs entre clubs : chaque club aligne ses joueurs (sauf un tiré au sort qui ne joue pas).
        (int dom, int ext)[] affiches = [(0, 1), (2, 0), (1, 2), (1, 0), (0, 2), (2, 1), (0, 1)];
        for (var m = 0; m < affiches.Length; m++)
        {
            var (d, e) = affiches[m];
            var match = new Match
            {
                Date = new DateOnly(2026, 9, 6).AddDays(m * 10), Competition = "Régional U19", Saison = "2026-2027",
                ClubDomicile = clubs[d], ClubExterieur = clubs[e], Lieu = $"Stade de {clubs[d].Ville}", Etat = EtatMatch.Termine,
            };
            foreach (var (club, estDomicile) in new[] { (clubs[d], true), (clubs[e], false) })
            {
                var effectif = joueurs.Where(j => j.Club == club).ToList();
                var absent = alea.Next(effectif.Count);
                for (var k = 0; k < effectif.Count; k++)
                {
                    if (k == absent) continue;
                    var j = effectif[k];
                    var attaquant = j.Poste is "Attaquant" or "Milieu";
                    var p = new Participation
                    {
                        Joueur = j, ClubId = club.Id, Titulaire = alea.Next(5) > 0, Minutes = alea.Next(4) == 0 ? 30 + alea.Next(40) : 90,
                        Buts = attaquant && alea.Next(3) == 0 ? 1 + alea.Next(2) : 0,
                        PassesDecisives = attaquant && alea.Next(4) == 0 ? 1 : 0,
                        PassesCles = alea.Next(4), TaclesGagnes = alea.Next(5), Interceptions = alea.Next(4),
                        CartonsJaunes = alea.Next(6) == 0 ? 1 : 0,
                        Note = Math.Round(5.5 + alea.NextDouble() * 3.5 + (j.Email != "joueur@demo.com" ? 0 : 0.03 * m * 10), 1),
                    };
                    p.Note = Math.Min(10, p.Note);
                    if (p.CartonsJaunes > 0) p.MotifCartons = "Tacle en retard";
                    match.Participations.Add(p);
                    for (var b = 0; b < p.Buts; b++)
                        match.Evenements.Add(new EvenementMatch { Minute = 5 + alea.Next(85), Type = TypeEvenement.But, Joueur = j, ClubId = club.Id });
                    if (p.PassesDecisives > 0)
                        match.Evenements.Add(new EvenementMatch { Minute = 5 + alea.Next(85), Type = TypeEvenement.PasseDecisive, Joueur = j, ClubId = club.Id });
                    if (p.CartonsJaunes > 0)
                        match.Evenements.Add(new EvenementMatch { Minute = 10 + alea.Next(80), Type = TypeEvenement.CartonJaune, Joueur = j, ClubId = club.Id, Detail = p.MotifCartons });
                    if (estDomicile) match.ButsDomicile += p.Buts; else match.ButsExterieur += p.Buts;
                }
            }
            ctx.Matchs.Add(match);
        }
        if (ctx.Matchs.Local.FirstOrDefault() is { } premier)
            premier.Videos.Add(new VideoMatch { Titre = "Résumé du match", Url = "https://www.youtube.com/watch?v=dQw4w9WgXcQ" });

        // Tests physiques : 3 séances, avec une légère progression.
        foreach (var j in joueurs)
        {
            var niveau = alea.NextDouble();
            for (var s = 0; s < 3; s++)
                foreach (var c in CriteresTests.Tous)
                {
                    var t = Math.Clamp(0.25 + niveau * 0.5 + s * 0.05 + (alea.NextDouble() - 0.5) * 0.1, 0, 1);
                    var valeur = c.Mauvais + (c.Excellent - c.Mauvais) * t;
                    ctx.Tests.Add(new TestPhysique { Joueur = j, Type = c.Type, Date = new DateOnly(2026, 9 + s, 15), Valeur = Math.Round(valeur, c.Unite == "s" ? 2 : 1) });
                }
        }

        Utilisateur Compte(string email, string nom, Role role, Club? club = null) =>
            new() { Email = email, Nom = nom, Role = role, Club = club, HashMotDePasse = hash, Valide = true };
        var recruteur = Compte("recruteur@demo.com", "Sarah Recruteuse", Role.Recruteur);
        recruteur.Organisation = "Agence Talents+ (indépendante)";
        var club2 = Compte("club2@demo.com", "Staff FC Horizon", Role.Club, clubs[1]);
        var joueurCompte = Compte("joueur@demo.com", joueurs[3].NomComplet, Role.Joueur, clubs[0]);
        joueurCompte.Joueur = joueurs[3];
        var nouveau = Compte("nouveau@demo.com", "Paul Nouveau", Role.Recruteur);
        nouveau.Valide = false;
        var ancien = Compte("ancien@demo.com", "Compte Désactivé", Role.Recruteur);
        ancien.Actif = false;
        ctx.Utilisateurs.AddRange(
            Compte("admin@demo.com", "Admin TalentScout", Role.Admin),
            Compte("club@demo.com", "Staff AS Étoile", Role.Club, clubs[0]),
            club2, recruteur, joueurCompte, nouveau, ancien);

        ctx.Propositions.AddRange(
            new Proposition { Joueur = joueurs[3], Expediteur = recruteur, Type = TypeProposition.Essai,
                Message = "Bonjour, vos dernières performances m'intéressent. Seriez-vous disponible pour un essai le mois prochain ?",
                EnvoyeeLe = DateTime.UtcNow.AddDays(-3) },
            new Proposition { Joueur = joueurs[3], Expediteur = club2, Type = TypeProposition.Contact,
                Message = "Le FC Horizon aimerait échanger avec vous sur la saison prochaine.", EnvoyeeLe = DateTime.UtcNow.AddDays(-1) });
        ctx.Favoris.AddRange(
            new Favori { RecruteurId = 0, Joueur = joueurs[3], NotePrivee = "Très bon volume de jeu, à revoir en match." },
            new Favori { RecruteurId = 0, Joueur = joueurs[11] });
        ctx.SaveChanges();
        foreach (var f in ctx.Favoris.Local) f.RecruteurId = recruteur.Id;
    }
}
