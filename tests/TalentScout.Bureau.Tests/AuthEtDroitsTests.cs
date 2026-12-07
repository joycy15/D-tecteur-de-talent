using Microsoft.EntityFrameworkCore;
using TalentScout.Bureau.Core.Data;
using TalentScout.Bureau.Core.Models;
using TalentScout.Bureau.Core.Services;

namespace TalentScout.Bureau.Tests;

public class AuthEtDroitsTests
{
    [Fact]
    public void Le_hachage_verifie_le_bon_mot_de_passe_seulement()
    {
        var hash = MotDePasse.Hacher("Demo123!");
        Assert.True(MotDePasse.Verifier("Demo123!", hash));
        Assert.False(MotDePasse.Verifier("demo123!", hash));
    }

    [Theory]
    [InlineData("admin@demo.com", Role.Admin)]
    [InlineData("CLUB@demo.com ", Role.Club)]
    [InlineData("recruteur@demo.com", Role.Recruteur)]
    [InlineData("joueur@demo.com", Role.Joueur)]
    public async Task Chaque_compte_de_demo_se_connecte(string email, Role role)
    {
        var r = await new AuthService(Base.Demo()).ConnexionAsync(email, DonneesDemo.MotDePasseDemo);
        Assert.True(r.Ok, r.Erreur);
        Assert.Equal(role, r.Valeur!.Role);
    }

    [Theory]
    [InlineData("nouveau@demo.com", "validation")]
    [InlineData("ancien@demo.com", "désactivé")]
    public async Task Compte_non_valide_ou_desactive_refuse(string email, string motCle)
    {
        var r = await new AuthService(Base.Demo()).ConnexionAsync(email, DonneesDemo.MotDePasseDemo);
        Assert.False(r.Ok);
        Assert.Contains(motCle, r.Erreur);
    }

    [Fact]
    public async Task Un_joueur_ne_peut_s_inscrire_que_si_son_club_l_a_enregistre()
    {
        var db = Base.Demo();
        var auth = new AuthService(db);
        var inconnu = await auth.InscriptionAsync(new(Role.Joueur, "Inconnu", "inconnu@demo.com", "Motdepasse1"));
        Assert.False(inconnu.Ok);

        await using (var ctx = db())
        {
            var fiche = await ctx.Joueurs.FirstAsync(j => j.Email != "joueur@demo.com");
            fiche.Email = "nouveau.joueur@demo.com";
            await ctx.SaveChangesAsync();
        }
        var relie = await auth.InscriptionAsync(new(Role.Joueur, "Nouveau", "Nouveau.Joueur@demo.com", "Motdepasse1"));
        Assert.True(relie.Ok, relie.Erreur);
        Assert.NotNull(relie.Valeur!.JoueurId);
        Assert.True(relie.Valeur.Valide);
    }

    [Fact]
    public async Task Un_club_inscrit_attend_la_validation_de_l_admin()
    {
        var db = Base.Demo();
        var r = await new AuthService(db).InscriptionAsync(new(Role.Club, "Coach", "coach@club.fr", "Motdepasse1", "US Nouvelle", "Nantes"));
        Assert.True(r.Ok, r.Erreur);
        Assert.False(r.Valeur!.Valide);

        await new AdminService(db).ValiderAsync(r.Valeur.Id);
        await using var ctx = db();
        Assert.True(ctx.Clubs.Single(c => c.Nom == "US Nouvelle").Valide);
    }

    [Fact]
    public void Droits_par_role()
    {
        var joueurAutreClub = new Joueur { Id = 1, ClubId = 2, VisibleRecruteurs = true };
        var joueurCache = new Joueur { Id = 2, ClubId = 2, VisibleRecruteurs = false };
        var staff1 = new Utilisateur { Role = Role.Club, ClubId = 1, Valide = true };
        var staff2 = new Utilisateur { Role = Role.Club, ClubId = 2, Valide = true };
        var recruteur = new Utilisateur { Role = Role.Recruteur, Valide = true };
        var joueur = new Utilisateur { Role = Role.Joueur, JoueurId = 1, Valide = true };

        Assert.True(Droits.PeutModifierJoueur(staff2, joueurAutreClub));
        Assert.False(Droits.PeutModifierJoueur(staff1, joueurAutreClub));
        Assert.False(Droits.PeutVoirJoueur(recruteur, joueurCache));
        Assert.True(Droits.PeutVoirJoueur(staff2, joueurCache));
        Assert.False(Droits.PeutVoirJoueur(joueur, joueurCache));
        Assert.True(Droits.PeutProposer(recruteur, joueurAutreClub));
        Assert.True(Droits.PeutProposer(staff1, joueurAutreClub));
        Assert.False(Droits.PeutProposer(staff2, joueurAutreClub));
        Assert.True(Droits.PeutModifierMatch(staff1, new Match { ClubDomicileId = 3, ClubExterieurId = 1 }));
        Assert.False(Droits.PeutModifierMatch(staff1, new Match { ClubDomicileId = 3, ClubExterieurId = 2 }));
    }

    [Fact]
    public async Task L_admin_desactive_un_joueur_mais_ne_le_modifie_pas_et_le_club_ne_peut_pas_le_masquer()
    {
        var db = Base.Demo();
        await using var ctx = db();
        var admin = await ctx.Utilisateurs.SingleAsync(u => u.Email == "admin@demo.com");
        var club = await ctx.Utilisateurs.SingleAsync(u => u.Email == "club@demo.com");
        var joueur = await ctx.Joueurs.AsNoTracking().FirstAsync(j => j.ClubId == club.ClubId);
        var service = new JoueurService(db);

        Assert.NotNull(await service.EnregistrerAsync(joueur, admin));
        joueur.VisibleRecruteurs = false;
        Assert.Null(await service.EnregistrerAsync(joueur, club));
        Assert.True((await service.ChargerAsync(joueur.Id))!.VisibleRecruteurs);

        Assert.NotNull(await service.ActiverAsync(joueur.Id, false, club));
        Assert.Null(await service.ActiverAsync(joueur.Id, false, admin));
        Assert.False((await service.ChargerAsync(joueur.Id))!.VisibleRecruteurs);
    }
}
