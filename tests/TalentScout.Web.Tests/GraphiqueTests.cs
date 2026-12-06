using TalentScout.Web.Services;

namespace TalentScout.Web.Tests;

public class GraphiqueTests
{
    private static readonly DateOnly D1 = new(2026, 9, 1), D2 = new(2026, 9, 11), D3 = new(2026, 9, 21);

    [Fact]
    public void LesDatesSontPlacéesProportionnellementEntreLesMarges()
    {
        Assert.Equal(GraphiqueGeometrie.MargeGauche, GraphiqueGeometrie.X(D1, D1, D3), 3);
        Assert.Equal(GraphiqueGeometrie.Largeur - GraphiqueGeometrie.MargeDroite, GraphiqueGeometrie.X(D3, D1, D3), 3);
        var milieu = (GraphiqueGeometrie.MargeGauche + GraphiqueGeometrie.Largeur - GraphiqueGeometrie.MargeDroite) / 2;
        Assert.Equal(milieu, GraphiqueGeometrie.X(D2, D1, D3), 3);
    }

    [Fact]
    public void UneSeuleDateEstCentrée()
    {
        var x = GraphiqueGeometrie.X(D1, D1, D1);
        Assert.InRange(x, GraphiqueGeometrie.MargeGauche, GraphiqueGeometrie.Largeur - GraphiqueGeometrie.MargeDroite);
    }

    [Fact]
    public void UneNoteHauteEstPlusHautQueUneNoteBasseEtLesBornesSontRespectées()
    {
        Assert.True(GraphiqueGeometrie.Y(9) < GraphiqueGeometrie.Y(5));
        Assert.Equal(GraphiqueGeometrie.MargeHaut, GraphiqueGeometrie.Y(10), 3);
        Assert.Equal(GraphiqueGeometrie.Y(10), GraphiqueGeometrie.Y(42), 3);
        Assert.Equal(GraphiqueGeometrie.Y(0), GraphiqueGeometrie.Y(-3), 3);
    }

    [Fact]
    public void MoyenneMobile_CalculeLaMoyenneDesTroisDerniersMatchs()
    {
        var points = new[] { new PointNote(D3, 9, "C"), new PointNote(D1, 6, "A"), new PointNote(D2, 7, "B") };
        var moyenne = GraphiqueGeometrie.MoyenneMobile(points);
        Assert.Equal([6.0, 6.5, 7.33], moyenne.Select(p => p.Note));
        Assert.Equal([D1, D2, D3], moyenne.Select(p => p.Date));
    }

    [Fact]
    public void Trace_ProduitUnPointParMatchAvecLePointCommeSeparateurDecimal()
    {
        var trace = GraphiqueGeometrie.Trace([new PointNote(D1, 7.5, "A"), new PointNote(D3, 8, "B")], D1, D3);
        Assert.Equal(2, trace.Split(' ').Length);
        Assert.DoesNotContain(";", trace);
        Assert.All(trace.Split(' '), p => Assert.Equal(2, p.Split(',').Length));
    }

    [Fact]
    public void Axe_SeResserreAutourDesNotesSansDepasserZeroDix()
    {
        Assert.Equal((4, 8), GraphiqueGeometrie.Axe([5.2, 6.1, 5.9]));
        Assert.Equal((0, 10), GraphiqueGeometrie.Axe([]));
        var (min, max) = GraphiqueGeometrie.Axe([9.8, 10]);
        Assert.InRange(min, 0, 10); Assert.Equal(10, max); Assert.True(max - min >= 4);
    }
}
