using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using TalentScout.Web.Data;
using TalentScout.Web.Models;
using TalentScout.Web.Services;

namespace TalentScout.Web.Tests;

public class GestionMatchsTests
{
    private sealed class Fabrique(DbContextOptions<ApplicationDbContext> options) : IDbContextFactory<ApplicationDbContext>
    {
        public ApplicationDbContext CreateDbContext() => new(options);
    }

    private static ClaimsPrincipal Utilisateur(string id, string role) =>
        new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, id), new Claim(ClaimTypes.Role, role)], "test"));

    private static readonly ClaimsPrincipal Admin = Utilisateur("admin", Roles.Admin);

    private static (EditionService Service, Fabrique Fabrique) Creer()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        var fabrique = new Fabrique(options);
        return (new EditionService(fabrique, new NotificationService(fabrique)), fabrique);
    }

    private static async Task<int> NouveauJoueur(Fabrique f, string prenom, string? creePar = null)
    {
        await using var db = f.CreateDbContext();
        var j = new Joueur { Prenom = prenom, Nom = "Test", Ville = "Douala", DateNaissance = new DateOnly(2009, 1, 1), CreeParId = creePar };
        db.Joueurs.Add(j); await db.SaveChangesAsync();
        return j.Id;
    }

    private static MatchForm Nouveau(int butsEquipe = 2, int buts = 1) => new()
    {
        Date = DateOnly.FromDateTime(DateTime.Today).AddDays(-3), Adversaire = "Racing", ButsEquipe = butsEquipe, ButsAdversaire = 1,
        Minutes = 80, Buts = buts, Note = 7,
    };

    private static DateOnly Aujourdhui => DateOnly.FromDateTime(DateTime.Today);

    [Fact]
    public void Validation_LeMotifEstObligatoireQuandIlYADesCartons()
    {
        var f = Nouveau(); f.CartonsJaunes = 1;
        Assert.Contains("motif", EditionService.Valider(f, Aujourdhui), StringComparison.OrdinalIgnoreCase);
        f.MotifCartons = "Faute tactique";
        Assert.Null(EditionService.Valider(f, Aujourdhui));
    }

    [Fact]
    public void Validation_UnJoueurQuiAJoueAAuMoinsUneMinute_EtUnAbsentNEstPasControle()
    {
        var f = Nouveau(); f.Minutes = 0;
        Assert.NotNull(EditionService.Valider(f, Aujourdhui));
        f.Joue = false; f.Buts = 9; f.CartonsRouges = 5;
        Assert.Null(EditionService.Valider(f, Aujourdhui));
    }

    [Fact]
    public async Task UnMatchPeutEtreAjouteAPlusieursJoueurs()
    {
        var (service, fabrique) = Creer();
        var a = await NouveauJoueur(fabrique, "A"); var b = await NouveauJoueur(fabrique, "B");
        Assert.True((await service.AjouterMatchAsync(a, Nouveau(), Admin)).Ok);

        var dispo = await service.MatchsDisponiblesAsync(b);
        var match = Assert.Single(dispo);
        Assert.Equal(1, match.NbJoueurs);
        Assert.Empty(await service.MatchsDisponiblesAsync(a));

        var existant = new MatchForm { MatchId = match.Id, Minutes = 45, Buts = 1, Note = 6 };
        Assert.True((await service.AjouterMatchAsync(b, existant, Admin)).Ok);

        await using var db = fabrique.CreateDbContext();
        Assert.Equal(1, await db.Matchs.CountAsync());
        Assert.Equal(2, await db.Performances.CountAsync());
    }

    [Fact]
    public async Task UnJoueurQuiNAPasJoueNApparaitPasDansSaListe()
    {
        var (service, fabrique) = Creer();
        var a = await NouveauJoueur(fabrique, "A"); var b = await NouveauJoueur(fabrique, "B");
        await service.AjouterMatchAsync(a, Nouveau(), Admin);
        var matchId = (await service.MatchsDisponiblesAsync(b)).Single().Id;

        var resultat = await service.AjouterMatchAsync(b, new MatchForm { MatchId = matchId, Joue = false }, Admin);

        Assert.True(resultat.Ok);
        await using var db = fabrique.CreateDbContext();
        Assert.Empty(await db.Performances.Where(p => p.JoueurId == b).ToListAsync());
    }

    [Fact]
    public async Task OnNePeutPasAjouterDeuxFoisLeMemeJoueurNiDepasserLeScore()
    {
        var (service, fabrique) = Creer();
        var a = await NouveauJoueur(fabrique, "A"); var b = await NouveauJoueur(fabrique, "B");
        await service.AjouterMatchAsync(a, Nouveau(butsEquipe: 2, buts: 2), Admin);
        var matchId = (await service.MatchsDisponiblesAsync(b)).Single().Id;

        Assert.False((await service.AjouterMatchAsync(a, new MatchForm { MatchId = matchId, Minutes = 30, Note = 5 }, Admin)).Ok);
        var trop = await service.AjouterMatchAsync(b, new MatchForm { MatchId = matchId, Minutes = 30, Buts = 1, Note = 5 }, Admin);
        Assert.False(trop.Ok);
        Assert.Contains("dépassent", trop.Message);
    }

    [Fact]
    public async Task LesCartonsGardentLeurMotif_EtLeMotifDisparaitSansCarton()
    {
        var (service, fabrique) = Creer();
        var a = await NouveauJoueur(fabrique, "A");
        var f = Nouveau(); f.CartonsJaunes = 1; f.MotifCartons = " Contestation ";
        await service.AjouterMatchAsync(a, f, Admin);
        await using (var db = fabrique.CreateDbContext())
            Assert.Equal("Contestation", (await db.Performances.SingleAsync()).MotifCartons);

        var perf = await Id(fabrique);
        var edition = (await service.ParticipationAsync(perf, Admin))!;
        edition.CartonsJaunes = 0;
        Assert.True((await service.ModifierParticipationAsync(perf, edition, Admin)).Ok);
        await using var db2 = fabrique.CreateDbContext();
        Assert.Equal("", (await db2.Performances.SingleAsync()).MotifCartons);
    }

    private static async Task<int> Id(Fabrique f) { await using var db = f.CreateDbContext(); return (await db.Performances.FirstAsync()).Id; }

    [Fact]
    public async Task MatchPartage_SeulesLesInfosDeLaParticipationChangent()
    {
        var (service, fabrique) = Creer();
        var a = await NouveauJoueur(fabrique, "A"); var b = await NouveauJoueur(fabrique, "B");
        await service.AjouterMatchAsync(a, Nouveau(), Admin);
        var matchId = (await service.MatchsDisponiblesAsync(b)).Single().Id;
        await service.AjouterMatchAsync(b, new MatchForm { MatchId = matchId, Minutes = 40, Note = 5 }, Admin);

        var perf = await Id(fabrique);
        var f = (await service.ParticipationAsync(perf, Admin))!;
        Assert.Equal(1, f.AutresJoueurs);
        f.Adversaire = "Autre équipe"; f.Minutes = 90;
        Assert.True((await service.ModifierParticipationAsync(perf, f, Admin)).Ok);

        await using var db = fabrique.CreateDbContext();
        Assert.Equal("Racing", (await db.Matchs.SingleAsync()).Adversaire);
        Assert.Equal(90, (await db.Performances.FirstAsync(p => p.Id == perf)).Minutes);
    }

    [Fact]
    public async Task DecocherAJoue_RetireLeMatchDeLaListeEtSupprimeLeMatchOrphelin()
    {
        var (service, fabrique) = Creer();
        var a = await NouveauJoueur(fabrique, "A");
        await service.AjouterMatchAsync(a, Nouveau(), Admin);
        var perf = await Id(fabrique);
        var f = (await service.ParticipationAsync(perf, Admin))!;
        f.Joue = false;

        Assert.True((await service.ModifierParticipationAsync(perf, f, Admin)).Ok);
        await using var db = fabrique.CreateDbContext();
        Assert.Empty(await db.Performances.ToListAsync());
        Assert.Empty(await db.Matchs.ToListAsync());
    }

    [Fact]
    public async Task LesDroitsSontRespectes()
    {
        var (service, fabrique) = Creer();
        var cree = await NouveauJoueur(fabrique, "A", creePar: "rec1");
        var recruteurProprietaire = Utilisateur("rec1", Roles.Recruteur);
        var autreRecruteur = Utilisateur("rec2", Roles.Recruteur);

        Assert.False((await service.AjouterMatchAsync(cree, Nouveau(), autreRecruteur)).Ok);
        Assert.True((await service.AjouterMatchAsync(cree, Nouveau(), recruteurProprietaire)).Ok);
        var perf = await Id(fabrique);
        Assert.Null(await service.ParticipationAsync(perf, autreRecruteur));
        Assert.False(await service.SupprimerMatchAsync(perf, autreRecruteur));
        Assert.False(await service.PeutModifierAsync(autreRecruteur, cree));
    }
}
