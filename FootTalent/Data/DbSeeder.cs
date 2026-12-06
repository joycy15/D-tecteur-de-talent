using FootTalent.Models;

namespace FootTalent.Data;

/// <summary>Données de test pour pouvoir essayer ton module sans les autres membres.</summary>
public static class DbSeeder
{
    /// <summary>Mot de passe de tous les comptes de test.</summary>
    public const string DemoPassword = "Foot2026!";

    public static void Seed(AppDbContext db)
    {
        if (db.Users.Any()) return;

        var staff = new List<AppUser>
        {
            new() { Email = "admin@foot.test", DisplayName = "Admin", Role = AppRoles.Admin },
            new() { Email = "coach@foot.test", DisplayName = "Coach Moussa", Role = AppRoles.Recruteur },
            new() { Email = "awa@foot.test", DisplayName = "Recruteuse Awa", Role = AppRoles.Recruteur },
            new() { Email = "nouveau@foot.test", DisplayName = "Recruteur non validé", Role = AppRoles.Recruteur, IsValidated = false },
        };
        staff.Add(new() { Email = "ancien@foot.test", DisplayName = "Compte désactivé (test)", Role = AppRoles.Joueur, IsActive = false });
        db.Users.AddRange(staff);
        db.SaveChanges();
        var coachId = staff[1].Id;

        // nom, âge, poste, pied, ville, club, niveau de base, progression, nb de matchs
        var specs = new (string Name, int Age, string Pos, string Foot, string City, string Club, double Base, double Drift, int Matches)[]
        {
            ("Karim Diallo", 16, "Milieu", "Droit", "Douala", "AS Littoral", 6.8, 0.15, 8),
            ("Jules Mbarga", 15, "Milieu", "Gauche", "Yaoundé", "Académie Capitale", 6.2, 0.05, 8),
            ("Ibrahim Sow", 16, "Milieu", "Droit", "Douala", "Étoile FC", 7.1, -0.10, 8),
            ("Lucas Ndiaye", 16, "Milieu", "Les deux", "Garoua", "Jeunesse FC", 5.9, 0.20, 3),
            ("Samuel Eto", 17, "Attaquant", "Droit", "Douala", "Étoile FC", 7.0, 0.20, 8),
            ("Paul Nkoulou", 15, "Défenseur", "Droit", "Yaoundé", "Académie Capitale", 6.4, 0.00, 7),
            ("Moussa Kane", 18, "Gardien", "Droit", "Bafoussam", "Racing Ouest", 6.7, 0.10, 8),
            ("Yanis Fofana", 16, "Attaquant", "Gauche", "Garoua", "Jeunesse FC", 6.0, -0.15, 8),
            ("Eric Tchoua", 16, "Milieu", "Gauche", "Bafoussam", "Racing Ouest", 6.5, 0.10, 6),
            ("Alain Bella", 17, "Milieu", "Droit", "Yaoundé", "Académie Capitale", 6.9, 0.05, 8),
        };

        // Les 4 premiers joueurs ont un compte (joueur1@foot.test ... joueur4@foot.test)
        var players = new List<Player>();
        for (int i = 0; i < specs.Length; i++)
        {
            var s = specs[i];
            int? userId = null;
            if (i < 4)
            {
                var u = new AppUser { Email = $"joueur{i + 1}@foot.test", DisplayName = s.Name, Role = AppRoles.Joueur };
                db.Users.Add(u);
                db.SaveChanges();
                userId = u.Id;
            }
            players.Add(new Player
            {
                UserId = userId, CreatedByRecruiterId = coachId, Name = s.Name, Age = s.Age, Position = s.Pos,
                PreferredFoot = s.Foot, City = s.City, Club = s.Club, IsVerified = i == 2
            });
        }
        db.Players.AddRange(players);
        db.SaveChanges();

        var opponents = new[] { "FC Rivière", "AS Montagne", "Union Sportive", "Olympique Nord", "Stade Sud", "Real Quartier", "Athletic Port", "FC Savane" };
        var matches = new List<MatchGame>();
        for (int m = 0; m < 8; m++)
            matches.Add(new MatchGame { Date = DateTime.Today.AddDays(-7 * (8 - m)), Opponent = opponents[m] });
        db.Matches.AddRange(matches);
        db.SaveChanges();

        var rnd = new Random(42);
        for (int i = 0; i < specs.Length; i++)
        {
            var s = specs[i];
            // les joueurs ayant peu de matchs jouent les derniers matchs
            for (int m = 8 - s.Matches; m < 8; m++)
            {
                var rating = Math.Clamp(s.Base + s.Drift * (m - 3.5) + (rnd.NextDouble() - 0.5) * 1.6, 3, 10);
                rating = Math.Round(rating * 2) / 2;
                int goals = s.Pos switch
                {
                    "Attaquant" => rnd.NextDouble() < 0.4 ? rnd.Next(1, 3) : 0,
                    "Milieu" => rnd.NextDouble() < 0.15 ? 1 : 0,
                    _ => 0
                };
                int assists = s.Pos is "Milieu" or "Attaquant" && rnd.NextDouble() < 0.25 ? 1 : 0;
                db.PlayerStats.Add(new PlayerMatchStat
                {
                    PlayerId = players[i].Id, MatchGameId = matches[m].Id, Minutes = rnd.Next(45, 91),
                    Goals = goals, Assists = assists, Rating = rating
                });
            }
        }

        // un peu de médias, de favoris, de notes et de demandes pour tester
        db.MediaItems.Add(new MediaItem { PlayerId = players[0].Id, Kind = "YouTube", Title = "Résumé de match", Url = "https://www.youtube.com/watch?v=aqz-KE-bpKQ" });
        db.MediaItems.Add(new MediaItem { PlayerId = players[4].Id, Kind = "YouTube", Title = "Ses meilleurs buts", Url = "https://www.youtube.com/watch?v=aqz-KE-bpKQ" });
        db.Favorites.Add(new Favorite { RecruiterId = coachId, PlayerId = players[2].Id });
        db.PrivateNotes.Add(new PrivateNote { RecruiterId = coachId, PlayerId = players[2].Id, Text = "Très bonne vision du jeu. À revoir en essai." });
        db.ContactRequests.Add(new ContactRequest { RecruiterId = coachId, PlayerId = players[0].Id, Message = "Bonjour, j'aimerais te rencontrer pour un essai." });
        db.SaveChanges();

        // Tous les comptes de test ont le même mot de passe (haché une seule fois).
        var hash = FootTalent.Services.PasswordHasher.Hash(DemoPassword);
        foreach (var u in db.Users.Where(u => u.PasswordHash == "")) u.PasswordHash = hash;
        db.SaveChanges();
    }
}