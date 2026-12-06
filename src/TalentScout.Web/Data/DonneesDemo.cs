using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TalentScout.Web.Models;

namespace TalentScout.Web.Data;

// Crée les rôles, 3 comptes de démonstration et quelques joueurs fictifs.
// Ne s'exécute que si la base est vide, donc on peut relancer l'appli sans danger.
public static class DonneesDemo
{
    // Mot de passe valable uniquement pour la démo en local.
    private const string MotDePasseDemo = "Demo123!";

    public static async Task InitialiserAsync(IServiceProvider services)
    {
        var db = services.GetRequiredService<ApplicationDbContext>();
        await db.Database.MigrateAsync();

        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in Roles.Tous)
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole(role));

        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        await CreerUtilisateurAsync(userManager, "admin@demo.com", "Administrateur", Roles.Admin);
        var compteRecruteur = await CreerUtilisateurAsync(userManager, "recruteur@demo.com", "Recruteur Démo", Roles.Recruteur);
        var compteJoueur = await CreerUtilisateurAsync(userManager, "joueur@demo.com", "Joueur Démo", Roles.Joueur);

        // Deux comptes pour montrer le rôle de l'administrateur : un recruteur à valider et un compte désactivé.
        await CreerUtilisateurAsync(userManager, "nouveau@demo.com", "Recruteur à valider", Roles.Recruteur, valide: false);
        await CreerUtilisateurAsync(userManager, "ancien@demo.com", "Joueur désactivé", Roles.Joueur, actif: false);

        if (await db.Joueurs.AnyAsync()) return;

        var rng = new Random(42); // graine fixe : mêmes données à chaque installation
        var villes = new[] { "Douala", "Yaoundé", "Bafoussam", "Garoua", "Limbé" };
        var clubs = new[] { "AS Littoral", "Union Centre", "FC Ouest", "Racing Nord", "Océan FC" };
        var noms = new[] { ("Mbarga", "Éric"), ("Ndiaye", "Samuel"), ("Fotso", "Brice"), ("Tchoumi", "Alain"), ("Essomba", "Yann"),
                           ("Nkoulou", "Paul"), ("Atangana", "Joël"), ("Kamga", "Rémi"), ("Biyik", "Cédric"), ("Onana", "Théo"),
                           ("Mvondo", "Hugo"), ("Njoya", "Idriss"), ("Eto'o", "Landry"), ("Abena", "Marc"), ("Tagne", "Steve") };

        var joueurs = new List<Joueur>();
        for (var i = 0; i < noms.Length; i++)
        {
            joueurs.Add(new Joueur
            {
                Nom = noms[i].Item1,
                Prenom = noms[i].Item2,
                DateNaissance = new DateOnly(2007 + rng.Next(0, 4), rng.Next(1, 13), rng.Next(1, 28)),
                Poste = (Poste)(i % 4),
                PiedFort = rng.Next(0, 4) == 0 ? "Gauche" : "Droit",
                Ville = villes[rng.Next(villes.Length)],
                Club = clubs[rng.Next(clubs.Length)],
                UserId = i == 0 ? compteJoueur.Id : null,
                CreeParId = i >= 5 && i < 9 ? compteRecruteur.Id : null, // quelques fiches créées par le recruteur de démo
                Verifie = i < 3,
            });
        }
        db.Joueurs.AddRange(joueurs);

        var adversaires = new[] { "Racing Nord", "Union Centre", "AS Littoral", "FC Ouest", "Océan FC", "Étoile Sud" };
        var matchs = Enumerable.Range(0, 8).Select(i => new Match
        {
            Date = DateOnly.FromDateTime(DateTime.Today.AddDays(-14 * (8 - i))),
            Adversaire = adversaires[i % adversaires.Length],
            Competition = "Championnat jeunes",
            Domicile = i % 2 == 0,
            ButsEquipe = rng.Next(0, 4),
            ButsAdversaire = rng.Next(0, 4),
        }).ToList();
        db.Matchs.AddRange(matchs);
        await db.SaveChangesAsync();

        foreach (var joueur in joueurs)
        {
            var niveau = 5.0 + rng.NextDouble() * 2.0;
            var progression = (rng.NextDouble() - 0.3) * 0.2;
            for (var m = 0; m < matchs.Count; m++)
            {
                if (rng.Next(0, 12) == 0) continue; // n'a pas joué ce match : il n'apparaît pas dans sa liste
                var jaune = rng.Next(0, 10) == 0;
                var minutes = rng.Next(30, 91);
                db.Performances.Add(new PerformanceMatch
                {
                    JoueurId = joueur.Id,
                    MatchId = matchs[m].Id,
                    Minutes = minutes,
                    Buts = joueur.Poste == Poste.Attaquant ? rng.Next(0, 3) : joueur.Poste == Poste.Milieu ? rng.Next(0, 2) : 0,
                    PassesDecisives = rng.Next(0, 2),
                    PassesCles = rng.Next(0, 4),
                    TaclesGagnes = joueur.Poste is Poste.Defenseur or Poste.Milieu ? rng.Next(0, 5) : rng.Next(0, 2),
                    Interceptions = joueur.Poste == Poste.Defenseur ? rng.Next(0, 5) : rng.Next(0, 2),
                    CartonsJaunes = jaune ? 1 : 0,
                    MotifCartons = jaune ? (rng.Next(0, 2) == 0 ? "Faute tactique" : "Contestation") : "",
                    CartonsRouges = 0,
                    Note = Math.Round(Math.Clamp(niveau + progression * m + (rng.NextDouble() - 0.5), 3, 10), 1),
                });
            }
        }
        await db.SaveChangesAsync();
    }

    private static async Task<ApplicationUser> CreerUtilisateurAsync(UserManager<ApplicationUser> userManager, string email, string nom, string role, bool valide = true, bool actif = true)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user is not null) return user;

        user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true, NomAffiche = nom, Valide = valide, Actif = actif };
        var resultat = await userManager.CreateAsync(user, MotDePasseDemo);
        if (!resultat.Succeeded)
            throw new InvalidOperationException("Création du compte démo impossible : " + string.Join(", ", resultat.Errors.Select(e => e.Description)));
        await userManager.AddToRoleAsync(user, role);
        return user;
    }
}
