using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using TalentScout.Web.Models;
using TalentScout.Web.Services;

namespace TalentScout.Web.Tests;

public class DroitsEtValidationTests
{
    private static ClaimsPrincipal Utilisateur(string id, string role) =>
        new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, id), new Claim(ClaimTypes.Role, role)], "test"));

    private static readonly Joueur Fiche = new() { Id = 1, UserId = "joueur-1", CreeParId = "recruteur-1" };

    [Fact]
    public void Admin_ModifieToutesLesFiches() => Assert.True(Droits.PeutModifier(Utilisateur("a", "Admin"), Fiche));

    [Fact]
    public void Joueur_ModifieSeulementSaFiche()
    {
        Assert.True(Droits.PeutModifier(Utilisateur("joueur-1", "Joueur"), Fiche));
        Assert.False(Droits.PeutModifier(Utilisateur("joueur-2", "Joueur"), Fiche));
    }

    [Fact]
    public void Recruteur_ModifieSeulementLesFichesQuIlACreees()
    {
        Assert.True(Droits.PeutModifier(Utilisateur("recruteur-1", "Recruteur"), Fiche));
        Assert.False(Droits.PeutModifier(Utilisateur("recruteur-2", "Recruteur"), Fiche));
    }

    [Fact]
    public void Visiteur_NeModifieRien() => Assert.False(Droits.PeutModifier(new ClaimsPrincipal(new ClaimsIdentity()), Fiche));

    [Fact]
    public void PeutSuivre_ReserveAuxRecruteursEtAdmins()
    {
        Assert.True(Droits.PeutSuivre(Utilisateur("a", "Admin")));
        Assert.True(Droits.PeutSuivre(Utilisateur("r", "Recruteur")));
        Assert.False(Droits.PeutSuivre(Utilisateur("j", "Joueur")));
    }

    private static readonly DateOnly Aujourdhui = new(2026, 12, 6);

    [Fact]
    public void Match_Valide_EstAccepte() =>
        Assert.Null(EditionService.Valider(new MatchForm { Adversaire = "FC Test", Date = new DateOnly(2026, 12, 1), ButsEquipe = 2, Buts = 1, Note = 7 }, Aujourdhui));

    [Theory]
    [InlineData("adversaire")]
    [InlineData("futur")]
    [InlineData("minutes")]
    [InlineData("buts")]
    [InlineData("note")]
    [InlineData("rouge")]
    [InlineData("absent")]
    public void Match_Invalide_EstRefuse(string cas)
    {
        var f = new MatchForm { Adversaire = "FC Test", Date = new DateOnly(2026, 12, 1), ButsEquipe = 2, Buts = 1, Note = 7 };
        switch (cas)
        {
            case "adversaire": f.Adversaire = " "; break;
            case "futur": f.Date = Aujourdhui.AddDays(3); break;
            case "minutes": f.Minutes = 200; break;
            case "buts": f.Buts = 5; break;              // plus de buts que l'équipe
            case "note": f.Note = 11; break;
            case "rouge": f.CartonsRouges = 2; break;
            case "absent": f.Minutes = 0; break;         // 0 minute mais 1 but
        }
        Assert.NotNull(EditionService.Valider(f, Aujourdhui));
    }

    [Fact]
    public void Joueur_Valide_EstAccepte() =>
        Assert.Null(EditionService.Valider(new JoueurForm { Prenom = "Léo", Nom = "Test", Ville = "Douala", DateNaissance = new DateOnly(2009, 5, 1) }, Aujourdhui));

    [Theory]
    [InlineData("", "Test", "Douala", 2009)]
    [InlineData("Léo", "Test", "", 2009)]
    [InlineData("Léo", "Test", "Douala", 2025)]   // trop jeune
    [InlineData("Léo", "Test", "Douala", 1950)]   // trop âgé
    public void Joueur_Invalide_EstRefuse(string prenom, string nom, string ville, int annee) =>
        Assert.NotNull(EditionService.Valider(new JoueurForm { Prenom = prenom, Nom = nom, Ville = ville, DateNaissance = new DateOnly(annee, 1, 1) }, Aujourdhui));

    [Fact]
    public void ErreursDeMotDePasse_SontRegroupeesEnUnePhrase()
    {
        var describer = new FrenchIdentityErrors();
        var message = FrenchIdentityErrors.Format([describer.PasswordRequiresDigit(), describer.PasswordRequiresUpper(), describer.DuplicateEmail("x@y.fr")]);
        Assert.Contains("un chiffre", message);
        Assert.Contains("une majuscule", message);
        Assert.Contains("existe déjà", message);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(message, "Mot de passe trop faible"));
    }

    [Fact]
    public void BoiteDemo_ConserveLeDernierLienParAdresse()
    {
        var boite = new BoiteDemo();
        boite.Deposer("a@b.fr", "https://x/1");
        boite.Deposer("A@B.fr", "https://x/2");
        Assert.Equal("https://x/2", boite.Lien("a@b.fr"));
        Assert.Null(boite.Lien("autre@b.fr"));
    }
}
