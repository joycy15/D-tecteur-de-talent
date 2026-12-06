using Microsoft.EntityFrameworkCore;
using TalentScout.Web.Data;
using TalentScout.Web.Services;

namespace TalentScout.Web.Tests;

public class NotificationServiceTests
{
    private sealed class Fabrique(DbContextOptions<ApplicationDbContext> options) : IDbContextFactory<ApplicationDbContext>
    {
        public ApplicationDbContext CreateDbContext() => new(options);
    }

    private static NotificationService Creer()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        return new NotificationService(new Fabrique(options));
    }

    [Fact]
    public async Task UneNotificationCreeEstNonLueEtVisibleSeulementParSonDestinataire()
    {
        var service = Creer();
        await service.CreerAsync("u1", "Bonjour", "mon-espace");

        Assert.Equal(1, await service.NombreNonLuesAsync("u1"));
        Assert.Equal(0, await service.NombreNonLuesAsync("u2"));
        Assert.Empty(await service.ListerAsync("u2"));
        Assert.Equal("mon-espace", (await service.ListerAsync("u1")).Single().Lien);
    }

    [Fact]
    public async Task MarquerLueEtToutMarquerLu()
    {
        var service = Creer();
        await service.CreerAsync("u1", "A");
        await service.CreerAsync("u1", "B");
        await service.CreerAsync("u1", "C");
        var premiere = (await service.ListerAsync("u1")).First();

        await service.MarquerLueAsync("u1", premiere.Id);
        Assert.Equal(2, await service.NombreNonLuesAsync("u1"));

        await service.MarquerToutesLuesAsync("u1");
        Assert.Equal(0, await service.NombreNonLuesAsync("u1"));
    }

    [Fact]
    public async Task UnUtilisateurNePeutPasMarquerLaNotificationDUnAutre()
    {
        var service = Creer();
        await service.CreerAsync("u1", "A");
        var n = (await service.ListerAsync("u1")).Single();

        await service.MarquerLueAsync("u2", n.Id);
        Assert.Equal(1, await service.NombreNonLuesAsync("u1"));
    }

    [Fact]
    public async Task SansDestinataireRienNEstCree()
    {
        var service = Creer();
        await service.CreerAsync(null, "A");
        await service.CreerAsync("", "B");
        Assert.Empty(await service.ListerAsync(""));
    }
}
