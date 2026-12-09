using Microsoft.EntityFrameworkCore;
using TalentScout.Bureau.Core.Data;
using TalentScout.Bureau.Core.Models;
using TalentScout.Bureau.Core.Services;

namespace TalentScout.Bureau.Tests;

/// <summary>Joueur indépendant (sans club dans l'appli) : il saisit lui-même sa fiche, ses tests et ses matchs.</summary>
public class JoueurIndependantTests
{
    private static async Task<(Func<AppDbContext> Db, Utilisateur Moi)> IndependantAsync()
    {
        var db = Base.Demo();
        var r = await new AuthService(db).InscriptionAsync(new(Role.Joueur, "Moussa Ba", "moussa.ba@gmail.com", "Motdepasse1",
            DateNaissance: new DateOnly(2008, 3, 14), Poste: "Attaquant"));
        Assert.True(r.Ok, r.Erreur);
        return (db, r.Valeur!);
    }

    [Fact]
    public async Task Il_modifie_sa_fiche_mais_ne_peut_ni_se_rattacher_a_un_club_ni_la_supprimer()
    {
        var (db, moi) = await IndependantAsync();
        var service = new JoueurService(db);
        var fiche = (await service.ChargerAsync(moi.JoueurId!.Value))!;
        fiche.TailleCm = 178; fiche.ClubId = 1; fiche.Club = null; fiche.Participations = []; fiche.Tests = [];
        Assert.Null(await service.EnregistrerAsync(fiche, moi));
        var apres = (await service.ChargerAsync(fiche.Id))!;
        Assert.Equal(178, apres.TailleCm);
        Assert.Null(apres.ClubId);
        Assert.NotNull(await service.SupprimerAsync(fiche.Id, moi));
    }

    [Fact]
    public async Task Il_ajoute_ses_tests_marques_declares_par_le_joueur()
    {
        var (db, moi) = await IndependantAsync();
        var t = new TestPhysique { JoueurId = moi.JoueurId!.Value, Date = new DateOnly(2026, 11, 1), Type = TypeTest.Vitesse30m, Valeur = 4.2 };
        Assert.Null(await new JoueurService(db).AjouterTestAsync(t, moi));
        await using var ctx = db();
        Assert.True((await ctx.Tests.SingleAsync(x => x.JoueurId == moi.JoueurId)).DeclareParJoueur);
    }

    [Fact]
    public async Task Il_ne_touche_pas_a_la_fiche_d_un_autre_joueur()
    {
        var (db, moi) = await IndependantAsync();
        int autre;
        await using (var ctx = db()) autre = (await ctx.Joueurs.FirstAsync(j => j.Id != moi.JoueurId)).Id;
        var t = new TestPhysique { JoueurId = autre, Date = new DateOnly(2026, 11, 1), Type = TypeTest.Vitesse30m, Valeur = 4.2 };
        Assert.NotNull(await new JoueurService(db).AjouterTestAsync(t, moi));
    }

    [Fact]
    public async Task Il_declare_un_match_avec_son_club_hors_appli_et_remplit_sa_ligne()
    {
        var (db, moi) = await IndependantAsync();
        var matchs = new MatchService(db);
        var monClub = await matchs.ClubAdversaireAsync("FC Quartier");
        var adversaire = await matchs.ClubAdversaireAsync("AS Voisins");
        var r = await matchs.EnregistrerAsync(new Match
        {
            Date = new DateOnly(2026, 11, 20), Competition = "District", Saison = "2026-2027",
            ClubDomicileId = monClub.Id, ClubExterieurId = adversaire.Id,
        }, moi);
        Assert.True(r.Ok, r.Erreur);
        var match = r.Valeur!;
        Assert.True(match.DeclareParJoueur);

        Assert.Null(await matchs.EnregistrerParticipationAsync(new Participation { MatchId = match.Id, JoueurId = moi.JoueurId!.Value, Minutes = 90, Note = 7.5 }, moi));
        Assert.Null(await matchs.AjouterEvenementAsync(new EvenementMatch { MatchId = match.Id, Minute = 12, Type = TypeEvenement.But, JoueurId = moi.JoueurId }, moi));
        Assert.Null(await matchs.AjouterEvenementAsync(new EvenementMatch { MatchId = match.Id, Minute = 70, Type = TypeEvenement.But, NomJoueurLibre = "N°9 adverse", ClubId = adversaire.Id }, moi));

        var charge = (await matchs.ChargerAsync(match.Id))!;
        Assert.Equal((1, 1), (charge.ButsDomicile, charge.ButsExterieur));
        var ligne = charge.Participations.Single();
        Assert.Equal((monClub.Id, 1), (ligne.ClubId, ligne.Buts));

        // Le match compte dans son score et apparaît dans « Mes matchs ».
        var fiche = (await new JoueurService(db).ChargerAsync(moi.JoueurId.Value))!;
        Assert.Equal(1, Classements.Calculer(fiche).NbMatchs);
        Assert.Single(await matchs.ListeAsync(new FiltreMatchs(MesMatchs: moi)));
    }

    [Fact]
    public async Task Il_ne_declare_pas_de_match_pour_un_club_de_l_appli_ni_pour_un_autre_joueur()
    {
        var (db, moi) = await IndependantAsync();
        var matchs = new MatchService(db);
        int clubAppli, joueurAutre;
        await using (var ctx = db())
        {
            clubAppli = (await ctx.Clubs.FirstAsync(c => !c.HorsAppli)).Id;
            joueurAutre = (await ctx.Joueurs.FirstAsync(j => j.ClubId != null)).Id;
        }
        var adversaire = await matchs.ClubAdversaireAsync("AS Voisins");
        var refuse = await matchs.EnregistrerAsync(new Match { Date = new DateOnly(2026, 11, 20), Competition = "District", ClubDomicileId = clubAppli, ClubExterieurId = adversaire.Id }, moi);
        Assert.False(refuse.Ok);

        var monClub = await matchs.ClubAdversaireAsync("FC Quartier");
        var m = (await matchs.EnregistrerAsync(new Match { Date = new DateOnly(2026, 11, 20), Competition = "District", ClubDomicileId = monClub.Id, ClubExterieurId = adversaire.Id }, moi)).Valeur!;
        Assert.NotNull(await matchs.EnregistrerParticipationAsync(new Participation { MatchId = m.Id, JoueurId = joueurAutre, Minutes = 90, Note = 7 }, moi));
    }

    [Fact]
    public async Task Un_joueur_de_club_ne_saisit_toujours_rien_lui_meme()
    {
        var db = Base.Demo();
        var joueurClub = (await new AuthService(db).ConnexionAsync("joueur@demo.com", DonneesDemo.MotDePasseDemo)).Valeur!;
        Assert.False(Droits.EstJoueurIndependant(joueurClub));
        var t = new TestPhysique { JoueurId = joueurClub.JoueurId!.Value, Date = new DateOnly(2026, 11, 1), Type = TypeTest.Vitesse30m, Valeur = 4.2 };
        Assert.NotNull(await new JoueurService(db).AjouterTestAsync(t, joueurClub));
    }
}
