using Microsoft.EntityFrameworkCore;
using TalentScout.Bureau.Core.Data;

namespace TalentScout.Bureau.Tests;

public static class Base
{
    /// <summary>Base en mémoire remplie avec les données de démonstration.</summary>
    public static Func<AppDbContext> Demo()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        using (var ctx = new AppDbContext(options)) { DonneesDemo.Remplir(ctx); ctx.SaveChanges(); }
        return () => new AppDbContext(options);
    }
}
