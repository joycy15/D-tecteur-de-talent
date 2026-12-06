using TalentScout.Web.Models;
using TalentScout.Web.Services;

namespace TalentScout.Web.Tests;

public class ScoreCalculatorTests
{
    private static PerformanceMatch Perf(double note, int buts = 0, int minutes = 90) => new()
    {
        Id = 1, JoueurId = 1, Minutes = minutes, Buts = buts, Note = note,
        Match = new Match { Date = new DateOnly(2026, 1, 1), Adversaire = "X", Competition = "C", ButsEquipe = 1, ButsAdversaire = 0 },
    };

    [Fact]
    public void Score_SansMatch_EstNul() => Assert.Null(ScoreCalculator.Score([]));

    [Fact]
    public void Score_UtiliseLaFormuleDuMembre4()
    {
        // note 7 → 70×.45 + contribution 0 + minutes 100×.10 + victoire 100×.15 + discipline 100×.10 = 66,5
        Assert.Equal(66.5, ScoreCalculator.Score([Perf(7)]));
    }

    [Fact]
    public void Score_MonteAvecLesButs()
        => Assert.True(ScoreCalculator.Score([Perf(7, buts: 2)]) > ScoreCalculator.Score([Perf(7)]));

    [Fact]
    public void Tendance_PasAssezDeMatchs()
        => Assert.Equal(Tendance.PasAssezDeMatchs, ScoreCalculator.TendanceDe([6, 7, 8]));

    [Fact]
    public void Tendance_EnHausse_QuandLesTroisDerniersSontMeilleurs()
        => Assert.Equal(Tendance.Hausse, ScoreCalculator.TendanceDe([5, 5, 7, 8, 8]));

    [Fact]
    public void Tendance_EnBaisse_QuandLesTroisDerniersSontMoinsBons()
        => Assert.Equal(Tendance.Baisse, ScoreCalculator.TendanceDe([8, 8, 6, 5, 5]));

    [Theory]
    [InlineData(2008, 6, 15, 2026, 6, 14, 17)]
    [InlineData(2008, 6, 15, 2026, 6, 15, 18)]
    public void Age_TientCompteDuJourDAnniversaire(int ny, int nm, int nd, int ay, int am, int ad, int attendu)
        => Assert.Equal(attendu, ScoreCalculator.Age(new DateOnly(ny, nm, nd), new DateOnly(ay, am, ad)));

    [Theory]
    [InlineData(14, 0, 14)]
    [InlineData(16, 15, 16)]
    [InlineData(18, 17, 18)]
    [InlineData(25, 21, 200)]
    public void TrancheAge_ClasseLesAges(int age, int min, int max)
    {
        var tranche = ScoreCalculator.TrancheAge(age);
        Assert.Equal((min, max), (tranche.Min, tranche.Max));
    }
}
