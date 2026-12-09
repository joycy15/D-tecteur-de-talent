using Microsoft.EntityFrameworkCore;
using TalentScout.Bureau.Core.Data;

namespace TalentScout.Bureau.Tests;

/// <summary>Vérifie migrations + données de démo sur un vrai PostgreSQL, seulement si TALENTSCOUT_TEST_DB est définie.</summary>
public class PostgresTests
{
    [Fact]
    public async Task Migrations_et_donnees_demo_sur_postgres()
    {
        var chaine = Environment.GetEnvironmentVariable("TALENTSCOUT_TEST_DB");
        if (string.IsNullOrEmpty(chaine)) return;
        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(chaine).Options;
        await using (var ctx = new AppDbContext(options)) await ctx.Database.EnsureDeletedAsync();
        await using (var ctx = new AppDbContext(options)) await DonneesDemo.InitialiserAsync(ctx);
        await using (var ctx = new AppDbContext(options))
        {
            Assert.Equal(3, await ctx.Clubs.CountAsync());
            Assert.True(await ctx.Participations.AnyAsync());
            // 7 comptes de démo + un compte automatique (mot de passe par défaut) par joueur de club.
            Assert.Equal(7, await ctx.Utilisateurs.CountAsync(u => !u.DoitChangerMotDePasse));
            Assert.Equal(await ctx.Joueurs.CountAsync(j => j.ClubId != null), await ctx.Utilisateurs.CountAsync(u => u.JoueurId != null));
        }
    }
}
