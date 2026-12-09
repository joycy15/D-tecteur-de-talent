using Microsoft.EntityFrameworkCore;
using TalentScout.Bureau.Core.Models;
using TalentScout.Bureau.Core.Services;

namespace TalentScout.Bureau.Tests;

public class ComptesJoueursTests
{
    private static async Task<Utilisateur> ClubAsync(Func<TalentScout.Bureau.Core.Data.AppDbContext> db)
    {
        await using var ctx = db();
        return await ctx.Utilisateurs.SingleAsync(u => u.Email == "club@demo.com");
    }

    private static Joueur NouveauJoueur(string email) => new()
    {
        Prenom = "Ibrahim", Nom = "Sow", Email = email, Poste = "Défenseur", DateNaissance = new DateOnly(2007, 5, 2),
    };

    [Fact]
    public async Task Le_club_ajoute_un_joueur_et_son_compte_est_cree_avec_le_mot_de_passe_par_defaut()
    {
        var db = Base.Demo();
        var club = await ClubAsync(db);
        Assert.Null(await new JoueurService(db).EnregistrerAsync(NouveauJoueur("Ibrahim.Sow@gmail.com"), club));

        var auth = new AuthService(db);
        var r = await auth.ConnexionAsync("ibrahim.sow@gmail.com", ComptesJoueurs.MotDePasseParDefaut);
        Assert.True(r.Ok, r.Erreur);
        Assert.Equal(Role.Joueur, r.Valeur!.Role);
        Assert.Equal(club.ClubId, r.Valeur.ClubId);
        Assert.NotNull(r.Valeur.JoueurId);
        Assert.True(r.Valeur.DoitChangerMotDePasse);

        // Première connexion : il choisit son mot de passe, l'ancien ne marche plus.
        Assert.Null(await auth.DefinirMotDePasseAsync(r.Valeur.Id, "MonCode2026", "MonCode2026"));
        Assert.False((await auth.ConnexionAsync("ibrahim.sow@gmail.com", ComptesJoueurs.MotDePasseParDefaut)).Ok);
        var apres = await auth.ConnexionAsync("ibrahim.sow@gmail.com", "MonCode2026");
        Assert.True(apres.Ok, apres.Erreur);
        Assert.False(apres.Valeur!.DoitChangerMotDePasse);
    }

    [Theory]
    [InlineData("MonCode2026", "AutreCode2026", "identiques")]
    [InlineData(ComptesJoueurs.MotDePasseParDefaut, ComptesJoueurs.MotDePasseParDefaut, "différent")]
    [InlineData("court1", "court1", "8")]
    public async Task Le_nouveau_mot_de_passe_est_verifie(string nouveau, string confirmation, string motCle)
    {
        var db = Base.Demo();
        await new JoueurService(db).EnregistrerAsync(NouveauJoueur("ibrahim.sow@gmail.com"), await ClubAsync(db));
        var r = await new AuthService(db).ConnexionAsync("ibrahim.sow@gmail.com", ComptesJoueurs.MotDePasseParDefaut);
        var erreur = await new AuthService(db).DefinirMotDePasseAsync(r.Valeur!.Id, nouveau, confirmation);
        Assert.NotNull(erreur);
        Assert.Contains(motCle, erreur);
    }

    [Fact]
    public async Task S_inscrire_avec_l_e_mail_d_un_compte_cree_par_le_club_explique_quoi_faire()
    {
        var db = Base.Demo();
        await new JoueurService(db).EnregistrerAsync(NouveauJoueur("ibrahim.sow@gmail.com"), await ClubAsync(db));
        var r = await new AuthService(db).InscriptionAsync(new(Role.Joueur, "Ibrahim Sow", "ibrahim.sow@gmail.com", "MonCode2026"));
        Assert.False(r.Ok);
        Assert.Contains(ComptesJoueurs.MotDePasseParDefaut, r.Erreur);
    }

    [Fact]
    public async Task Changer_l_e_mail_de_la_fiche_change_celui_du_compte()
    {
        var db = Base.Demo();
        var club = await ClubAsync(db);
        var service = new JoueurService(db);
        var j = NouveauJoueur("ibrahim.sow@gmail.com");
        await service.EnregistrerAsync(j, club);
        j.Email = "ibrahim.sow2@gmail.com";
        Assert.Null(await service.EnregistrerAsync(j, club));
        Assert.True((await new AuthService(db).ConnexionAsync("ibrahim.sow2@gmail.com", ComptesJoueurs.MotDePasseParDefaut)).Ok);
    }

    [Fact]
    public async Task Un_e_mail_deja_pris_par_un_autre_compte_est_refuse()
    {
        var db = Base.Demo();
        var erreur = await new JoueurService(db).EnregistrerAsync(NouveauJoueur("recruteur@demo.com"), await ClubAsync(db));
        Assert.Contains("déjà utilisé", erreur);
    }

    [Fact]
    public async Task Au_demarrage_les_joueurs_des_clubs_sans_compte_en_recoivent_un()
    {
        var db = Base.Demo();
        await using (var ctx = db()) await ComptesJoueurs.CompleterAsync(ctx);
        await using (var ctx = db())
        {
            var avecClub = await ctx.Joueurs.Where(j => j.ClubId != null).Select(j => j.Id).ToListAsync();
            var lies = await ctx.Utilisateurs.Where(u => u.JoueurId != null).Select(u => u.JoueurId!.Value).ToListAsync();
            Assert.All(avecClub, id => Assert.Contains(id, lies));
            // Le compte de démo joueur@demo.com garde son mot de passe.
            Assert.False((await ctx.Utilisateurs.SingleAsync(u => u.Email == "joueur@demo.com")).DoitChangerMotDePasse);
        }
    }
}
