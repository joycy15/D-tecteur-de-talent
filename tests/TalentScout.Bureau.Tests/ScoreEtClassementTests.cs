using Microsoft.EntityFrameworkCore;
using TalentScout.Bureau.Core.Models;
using TalentScout.Bureau.Core.Services;

namespace TalentScout.Bureau.Tests;

public class ScoreEtClassementTests
{
    [Fact]
    public void Le_score_talent_combine_70_pourcent_matchs_et_30_pourcent_tests()
    {
        Assert.Equal(76.0, Classements.Combiner(80, 66.7));
        Assert.Equal(80, Classements.Combiner(80, null));
        Assert.Equal(50, Classements.Combiner(null, 50));
        Assert.Null(Classements.Combiner(null, null));
    }

    [Fact]
    public void Le_bareme_des_tests_respecte_le_sens_du_critere()
    {
        var vitesse = CriteresTests.De(TypeTest.Vitesse30m);
        Assert.True(vitesse.Note(4.0) > vitesse.Note(4.8)); // plus rapide = meilleure note
        Assert.Equal(100, vitesse.Note(3.5));
        Assert.Equal(0, CriteresTests.De(TypeTest.Detente).Note(10));
    }

    [Fact]
    public void Seul_le_dernier_test_de_chaque_critere_compte()
    {
        var tests = new List<TestPhysique>
        {
            new() { Type = TypeTest.Detente, Date = new DateOnly(2026, 9, 1), Valeur = 25 },   // 0/100
            new() { Type = TypeTest.Detente, Date = new DateOnly(2026, 10, 1), Valeur = 70 },  // 100/100
        };
        Assert.Equal(100, Classements.ScoreTests(tests));
    }

    [Fact]
    public void Classer_donne_le_meme_rang_aux_ex_aequo_et_aucun_rang_sans_score()
    {
        LigneClassement L(string nom, double? talent) => new(0, nom, "", 1, "Milieu", 18, true, new ScoreJoueur(talent, null, null, 0, 0, 0, null, Tendance.PasAssezDeMatchs));
        var r = Classements.Classer([L("A", 70), L("B", 80), L("C", 70), L("D", null)]);
        Assert.Equal(["B", "A", "C", "D"], r.Select(l => l.Nom));
        Assert.Equal([1, 2, 2, null], r.Select(l => l.Rang));
    }

    [Fact]
    public void Tendance_selon_les_derniers_matchs()
    {
        Assert.Equal(Tendance.PasAssezDeMatchs, Classements.TendanceDe([6, 7, 8]));
        Assert.Equal(Tendance.Hausse, Classements.TendanceDe([5, 5, 7, 7, 8]));
        Assert.Equal(Tendance.Baisse, Classements.TendanceDe([8, 8, 6, 6, 5]));
    }

    [Fact]
    public async Task Position_du_joueur_dans_son_club_et_dans_la_base()
    {
        var db = Base.Demo();
        await using var ctx = db();
        var joueur = await ctx.Utilisateurs.SingleAsync(u => u.Email == "joueur@demo.com");
        var pos = await new ClassementService(db).PositionAsync(joueur.JoueurId!.Value);
        Assert.Equal(6, pos.TailleClub);
        Assert.Equal(18, pos.TailleBase);
        Assert.InRange(pos.RangClub!.Value, 1, 6);
        Assert.InRange(pos.RangBase!.Value, pos.RangClub.Value, 18);
    }

    [Fact]
    public async Task Le_recruteur_ne_voit_dans_le_classement_que_les_joueurs_visibles()
    {
        var db = Base.Demo();
        await using var ctx = db();
        var recruteur = await ctx.Utilisateurs.SingleAsync(u => u.Email == "recruteur@demo.com");
        var lignes = await new ClassementService(db).ClassementAsync(recruteur, new FiltreClassement());
        Assert.Equal(17, lignes.Count);
        Assert.All(lignes, l => Assert.True(l.Visible));
    }
}
