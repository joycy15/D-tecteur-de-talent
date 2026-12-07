using Microsoft.EntityFrameworkCore;
using TalentScout.Bureau.Core.Models;
using TalentScout.Bureau.Core.Services;

namespace TalentScout.Bureau.Tests;

public class PropositionsTests
{
    [Fact]
    public async Task Cycle_complet_envoi_reponse_et_moderation()
    {
        var db = Base.Demo();
        await using var ctx = db();
        var recruteur = await ctx.Utilisateurs.SingleAsync(u => u.Email == "recruteur@demo.com");
        var joueurCompte = await ctx.Utilisateurs.SingleAsync(u => u.Email == "joueur@demo.com");
        var admin = await ctx.Utilisateurs.SingleAsync(u => u.Email == "admin@demo.com");
        var service = new PropositionService(db);
        var jid = joueurCompte.JoueurId!.Value;

        Assert.Null(await service.EnvoyerAsync(new Proposition { JoueurId = jid, Type = TypeProposition.Pret, Message = "Un prêt de six mois vous intéresse ?" }, recruteur));
        Assert.NotNull(await service.EnvoyerAsync(new Proposition { JoueurId = jid, Type = TypeProposition.Pret, Message = "Relance pour le prêt de six mois" }, recruteur));

        var recues = await service.RecuesParJoueurAsync(jid);
        var pret = recues.Single(p => p.Type == TypeProposition.Pret);
        Assert.Contains("Agence Talents+", pret.Expediteur);

        Assert.NotNull(await service.RepondreAsync(pret.Id, true, null, recruteur)); // seul le joueur répond
        Assert.Null(await service.RepondreAsync(pret.Id, true, "Avec plaisir", joueurCompte));
        Assert.NotNull(await service.RepondreAsync(pret.Id, false, null, joueurCompte)); // déjà répondu
        Assert.Equal(StatutProposition.Acceptee, (await service.EnvoyeesAsync(recruteur.Id)).Single(p => p.Id == pret.Id).Statut);

        Assert.Null(await service.SignalerAsync(pret.Id, joueurCompte));
        Assert.Single(await service.SignaleesAsync());
        Assert.NotNull(await service.ModererAsync(pret.Id, true, recruteur));
        Assert.Null(await service.ModererAsync(pret.Id, true, admin));
        Assert.Empty(await service.SignaleesAsync());
    }

    [Fact]
    public async Task Un_club_propose_aux_joueurs_des_autres_clubs_seulement()
    {
        var db = Base.Demo();
        await using var ctx = db();
        var club = await ctx.Utilisateurs.SingleAsync(u => u.Email == "club@demo.com");
        var sien = await ctx.Joueurs.FirstAsync(j => j.ClubId == club.ClubId);
        var autre = await ctx.Joueurs.FirstAsync(j => j.ClubId != club.ClubId && j.VisibleRecruteurs);
        var service = new PropositionService(db);
        Assert.NotNull(await service.EnvoyerAsync(new Proposition { JoueurId = sien.Id, Message = "Message assez long ici" }, club));
        Assert.Null(await service.EnvoyerAsync(new Proposition { JoueurId = autre.Id, Message = "Viens faire un essai chez nous !" }, club));
        Assert.Contains(await service.RecuesParLeClubAsync(autre.ClubId!.Value), p => p.JoueurId == autre.Id);
    }

    [Fact]
    public async Task Favoris_et_note_privee()
    {
        var db = Base.Demo();
        await using var ctx = db();
        var recruteur = await ctx.Utilisateurs.SingleAsync(u => u.Email == "recruteur@demo.com");
        var service = new PropositionService(db);
        var avant = (await service.FavorisAsync(recruteur.Id)).Count;
        var joueur = await ctx.Joueurs.FirstAsync(j => j.VisibleRecruteurs && !ctx.Favoris.Any(f => f.JoueurId == j.Id));
        Assert.True(await service.BasculerFavoriAsync(recruteur.Id, joueur.Id));
        var favori = (await service.FavorisAsync(recruteur.Id)).Single(f => f.JoueurId == joueur.Id);
        await service.EnregistrerNoteAsync(favori.Id, recruteur.Id, "Rapide, à suivre");
        Assert.Equal("Rapide, à suivre", (await service.FavorisAsync(recruteur.Id)).Single(f => f.JoueurId == joueur.Id).NotePrivee);
        Assert.False(await service.BasculerFavoriAsync(recruteur.Id, joueur.Id));
        Assert.Equal(avant, (await service.FavorisAsync(recruteur.Id)).Count);
    }

    [Fact]
    public async Task Les_emails_du_joueur_et_de_son_club_sont_trouves_et_le_lien_mailto_est_encode()
    {
        var db = Base.Demo();
        await using var ctx = db();
        var compte = await ctx.Utilisateurs.SingleAsync(u => u.Email == "joueur@demo.com");
        var emails = await new PropositionService(db).EmailsPourJoueurAsync(compte.JoueurId!.Value);
        Assert.Contains("joueur@demo.com", emails);
        Assert.Contains(emails, e => e.StartsWith("club"));
        var lien = PropositionService.Mailto(["a@b.fr"], "Essai & test", "Ligne 1\nLigne 2");
        Assert.Equal("mailto:a@b.fr?subject=Essai%20%26%20test&body=Ligne%201%0ALigne%202", lien);
        Assert.Equal("https://mail.google.com/mail/?view=cm&fs=1&to=a%40b.fr%2Cc%40d.fr&su=Essai&body=Salut", PropositionService.Gmail(["a@b.fr", "c@d.fr"], "Essai", "Salut"));
    }
}
