using TalentScout.Web.Models;
using TalentScout.Web.Services;

namespace TalentScout.Web.Tests;

public class RechercheRapideTests
{
    private static readonly string[] Villes = ["Douala", "Yaoundé", "Bafoussam"];

    [Fact]
    public void ComprendUnePhraseComplete()
    {
        var c = RechercheRapide.Analyser("Milieu gaucher de moins de 17 ans à Douala avec un score d'au moins 60", Villes);
        Assert.Equal(Poste.Milieu, c.Poste);
        Assert.Equal("Gauche", c.Pied);
        Assert.Equal(16, c.AgeMax);
        Assert.Equal("Douala", c.Ville);
        Assert.Equal(60, c.ScoreMin);
        Assert.Equal("", c.Texte);
    }

    [Theory]
    [InlineData("défenseur", Poste.Defenseur)]
    [InlineData("des attaquants", Poste.Attaquant)]
    [InlineData("gardien", Poste.Gardien)]
    public void ReconnaitLePoste(string phrase, Poste attendu) => Assert.Equal(attendu, RechercheRapide.Analyser(phrase, Villes).Poste);

    [Fact]
    public void AgeExactEtPlusDe()
    {
        var exact = RechercheRapide.Analyser("joueur de 18 ans", Villes);
        Assert.Equal((18, 18), (exact.AgeMin, exact.AgeMax));
        Assert.Equal(19, RechercheRapide.Analyser("plus de 18 ans", Villes).AgeMin);
    }

    [Fact]
    public void LeResteChercheDansLeNomOuLeClub()
    {
        var c = RechercheRapide.Analyser("attaquant Racing Nord en hausse", Villes);
        Assert.Equal(Poste.Attaquant, c.Poste);
        Assert.True(c.Hausse);
        Assert.Equal("racing nord", c.Texte);
    }

    [Fact]
    public void PhraseVide() => Assert.True(RechercheRapide.Analyser("  ", Villes).EstVide);

    [Fact]
    public void VilleSansAccent() => Assert.Equal("Yaoundé", RechercheRapide.Analyser("milieu a yaounde", Villes).Ville);
}
