using Microsoft.EntityFrameworkCore;
using TalentScout.Bureau.Core.Data;
using TalentScout.Bureau.Core.Models;
using TalentScout.Bureau.Core.Services;

namespace TalentScout.Bureau.Tests;

public class MatchsEtJoueursTests
{
    private static async Task<(Func<AppDbContext> Db, Utilisateur Staff, Match Match, Joueur Remplacant)> PreparerAsync()
    {
        var db = Base.Demo();
        await using var ctx = db();
        var staff = await ctx.Utilisateurs.SingleAsync(u => u.Email == "club@demo.com");
        var match = await ctx.Matchs.Include(m => m.Participations).FirstAsync(m => m.ClubDomicileId == staff.ClubId);
        // Un joueur du club qui n'a pas joué ce match.
        var remplacant = await ctx.Joueurs.FirstAsync(j => j.ClubId == staff.ClubId && !match.Participations.Select(p => p.JoueurId).Contains(j.Id));
        return (db, staff, match, remplacant);
    }

    [Fact]
    public async Task Un_but_dans_la_chronologie_met_a_jour_le_score_et_la_ligne_du_joueur()
    {
        var (db, staff, match, joueur) = await PreparerAsync();
        var service = new MatchService(db);

        var sansLigne = await service.AjouterEvenementAsync(new EvenementMatch { MatchId = match.Id, Minute = 50, Type = TypeEvenement.But, JoueurId = joueur.Id }, staff);
        Assert.Contains("feuille de match", sansLigne);

        Assert.Null(await service.EnregistrerParticipationAsync(new Participation { MatchId = match.Id, JoueurId = joueur.Id, Minutes = 30, Note = 7 }, staff));
        Assert.Null(await service.AjouterEvenementAsync(new EvenementMatch { MatchId = match.Id, Minute = 80, Type = TypeEvenement.But, JoueurId = joueur.Id }, staff));

        var apres = (await service.ChargerAsync(match.Id))!;
        Assert.Equal(match.ButsDomicile + 1, apres.ButsDomicile);
        Assert.Equal(1, apres.Participations.Single(p => p.JoueurId == joueur.Id).Buts);

        // « N'a pas joué » : la ligne, le but et le point au score disparaissent.
        var ligne = apres.Participations.Single(p => p.JoueurId == joueur.Id);
        Assert.Null(await service.RetirerParticipationAsync(ligne.Id, staff));
        var final = (await service.ChargerAsync(match.Id))!;
        Assert.Equal(match.ButsDomicile, final.ButsDomicile);
        Assert.DoesNotContain(final.Evenements, e => e.JoueurId == joueur.Id);
        Assert.DoesNotContain((await new JoueurService(db).ChargerAsync(joueur.Id))!.Participations, p => p.MatchId == match.Id);
    }

    [Fact]
    public async Task Un_carton_exige_un_motif()
    {
        var (db, staff, match, _) = await PreparerAsync();
        var joueurId = match.Participations.First(p => p.ClubId == staff.ClubId).JoueurId;
        var erreur = await new MatchService(db).AjouterEvenementAsync(
            new EvenementMatch { MatchId = match.Id, Minute = 20, Type = TypeEvenement.CartonJaune, JoueurId = joueurId }, staff);
        Assert.Contains("motif", erreur);
    }

    [Fact]
    public async Task Un_club_ne_saisit_pas_les_joueurs_de_l_adversaire()
    {
        var (db, staff, match, _) = await PreparerAsync();
        var adverse = match.Participations.First(p => p.ClubId != staff.ClubId);
        var erreur = await new MatchService(db).EnregistrerParticipationAsync(
            new Participation { MatchId = match.Id, JoueurId = adverse.JoueurId, Minutes = 90, Note = 9 }, staff);
        Assert.NotNull(erreur);
    }

    [Fact]
    public async Task Video_par_lien_valide_ou_refuse()
    {
        var (db, staff, match, _) = await PreparerAsync();
        var service = new MatchService(db);
        Assert.NotNull(await service.AjouterVideoAsync(new VideoMatch { MatchId = match.Id, Url = "pas un lien" }, staff));
        Assert.Null(await service.AjouterVideoAsync(new VideoMatch { MatchId = match.Id, Url = "https://youtu.be/abc" }, staff));
        Assert.Null(await service.AjouterVideoAsync(new VideoMatch { MatchId = match.Id, NomFichier = "but.mp4", Contenu = [1, 2, 3] }, staff));
        Assert.Contains(await service.VideosAsync(match.Id), v => v.NomFichier == "but.mp4");
    }

    [Fact]
    public async Task Un_club_inscrit_un_joueur_dans_son_club_avec_photo()
    {
        var (db, staff, _, _) = await PreparerAsync();
        var j = new Joueur { Prenom = "Léo", Nom = "Neuf", Poste = "Attaquant", DateNaissance = new DateOnly(2009, 3, 1), ClubId = 999, Photo = [1, 2, 3] };
        Assert.Contains("obligatoire", await new JoueurService(db).EnregistrerAsync(j, staff));
        j.Email = "leo@gmail";
        Assert.Contains("invalide", await new JoueurService(db).EnregistrerAsync(j, staff));
        j.Email = "leo.neuf@gmail.com";
        Assert.Null(await new JoueurService(db).EnregistrerAsync(j, staff));
        await using var ctx = db();
        var cree = await ctx.Joueurs.SingleAsync(x => x.Nom == "Neuf");
        Assert.Equal(staff.ClubId, cree.ClubId);
        Assert.NotNull(cree.Photo);
    }

    [Fact]
    public async Task Le_recruteur_ne_voit_pas_les_joueurs_masques()
    {
        var db = Base.Demo();
        await using var ctx = db();
        var recruteur = await ctx.Utilisateurs.SingleAsync(u => u.Email == "recruteur@demo.com");
        var liste = await new JoueurService(db).ListeAsync(recruteur, new FiltreJoueurs());
        Assert.All(liste, j => Assert.True(j.VisibleRecruteurs));
        Assert.True(await ctx.Joueurs.AnyAsync(j => !j.VisibleRecruteurs));
    }

    [Fact]
    public async Task Un_adversaire_hors_appli_est_cree_et_cache_des_listes_de_clubs()
    {
        var (db, staff, _, _) = await PreparerAsync();
        var matchs = new MatchService(db);
        var adv = await matchs.ClubAdversaireAsync("  FC Inconnu ");
        Assert.True(adv.HorsAppli);
        Assert.Equal(adv.Id, (await matchs.ClubAdversaireAsync("fc inconnu")).Id);

        var r = await matchs.EnregistrerAsync(new Match { ClubDomicileId = staff.ClubId!.Value, ClubExterieurId = adv.Id, Competition = "Amical", Date = new DateOnly(2026, 12, 1) }, staff);
        Assert.True(r.Ok);
        var auth = new AuthService(db);
        Assert.DoesNotContain(await auth.ClubsValidesAsync(), c => c.Id == adv.Id);
        Assert.Contains(await auth.ClubsValidesAsync(avecHorsAppli: true), c => c.Id == adv.Id);

        Assert.Null(await matchs.AjouterVideoAsync(new VideoMatch { MatchId = r.Valeur!.Id, Url = "youtube.com/watch?v=abc" }, staff));
        Assert.StartsWith("https://youtube.com", (await matchs.VideosAsync(r.Valeur.Id)).Single().Url);
        Assert.NotNull(await matchs.AjouterVideoAsync(new VideoMatch { MatchId = r.Valeur.Id, Url = "pas un lien" }, staff));

        // But d'un joueur adverse hors appli : nom saisi, le score bouge.
        Assert.Null(await matchs.AjouterEvenementAsync(new EvenementMatch { MatchId = r.Valeur.Id, Minute = 12, Type = TypeEvenement.But, ClubId = adv.Id, NomJoueurLibre = "Jean Dupont" }, staff));
        var m = (await matchs.ChargerAsync(r.Valeur.Id))!;
        Assert.Equal(1, m.ButsExterieur);
        Assert.Equal("Jean Dupont", m.Evenements.Single().NomAffiche);
    }

    [Fact]
    public async Task La_fiche_joueur_liste_les_videos_de_ses_matchs()
    {
        var (db, staff, match, _) = await PreparerAsync();
        var service = new MatchService(db);
        var joueurId = match.Participations.First().JoueurId;
        Assert.Null(await service.AjouterVideoAsync(new VideoMatch { MatchId = match.Id, Titre = "Résumé", Url = "https://youtu.be/x" }, staff));
        var videos = await service.VideosDuJoueurAsync(joueurId);
        Assert.Contains(videos, v => v.Titre == "Résumé" && v.MatchId == match.Id);
    }

    [Fact]
    public async Task Les_joueurs_sans_email_en_recoivent_un_au_demarrage()
    {
        var db = Base.Demo();
        await using (var ctx = db())
        {
            Assert.DoesNotContain(await ctx.Joueurs.ToListAsync(), j => string.IsNullOrEmpty(j.Email));
            var brice = await ctx.Joueurs.FirstAsync(j => j.Prenom == "Brice");
            Assert.Equal("brice.nkoulou@demo.com", brice.Email);
            brice.Email = null;
            await ctx.SaveChangesAsync();
            await TalentScout.Bureau.Core.Data.DonneesDemo.CompleterEmailsAsync(ctx);
        }
        await using var ctx2 = db();
        Assert.Equal("brice.nkoulou@eclosion.app", (await ctx2.Joueurs.FirstAsync(j => j.Prenom == "Brice")).Email);
    }

    [Fact]
    public async Task Le_joueur_et_son_club_ajoutent_des_videos_d_entrainement_sur_sa_fiche()
    {
        var (db, staff, match, _) = await PreparerAsync();
        var service = new MatchService(db);
        var joueurId = match.Participations.First(p => p.ClubId == staff.ClubId).JoueurId;
        Assert.Null(await service.AjouterVideoMatchJoueurPourTest(db, joueurId, staff));
        Assert.Null(await service.AjouterVideoAsync(new VideoMatch { MatchId = match.Id, Titre = "Match", Url = "https://youtu.be/m" }, staff));
        await using var ctx = db();
        var recruteur = await ctx.Utilisateurs.SingleAsync(u => u.Email == "recruteur@demo.com");
        Assert.NotNull(await service.AjouterVideoJoueurAsync(new VideoJoueur { JoueurId = joueurId, Url = "https://youtu.be/r" }, recruteur));
        var videos = await service.ToutesVideosDuJoueurAsync(joueurId);
        Assert.Equal("Entraînement", videos[0].Genre);
        Assert.True(videos[0].DuJoueur);
        Assert.Contains(videos, v => !v.DuJoueur && v.Titre == "Match");
    }
}

file static class Aide
{
    public static Task<string?> AjouterVideoMatchJoueurPourTest(this MatchService s, Func<TalentScout.Bureau.Core.Data.AppDbContext> db, int joueurId, Utilisateur staff) =>
        s.AjouterVideoJoueurAsync(new VideoJoueur { JoueurId = joueurId, Titre = "Séance de frappes", Genre = "Entraînement", Url = "youtube.com/watch?v=e" }, staff);
}
