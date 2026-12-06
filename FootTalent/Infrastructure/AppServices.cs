using FootTalent.Data;
using FootTalent.Models;
using FootTalent.Services;
using Microsoft.EntityFrameworkCore;

namespace FootTalent.Infrastructure;

/// <summary>Dossiers de données de l'application (base SQLite + photos), dans %LocalAppData%\FootTalent.</summary>
public static class AppPaths
{
    public static string DataDir { get; } = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FootTalent");

    public static string DbFile => System.IO.Path.Combine(DataDir, "foottalent.db");

    /// <summary>Photos de profil (chemin relatif stocké en base : uploads/profils/xxx.jpg).</summary>
    public static string UploadsDir => System.IO.Path.Combine(DataDir, "uploads", "profils");
}

/// <summary>Remplace l'injection de dépendances de Blazor : une fabrique de DbContext créée à la main.</summary>
public sealed class SqliteContextFactory : IDbContextFactory<AppDbContext>
{
    private readonly DbContextOptions<AppDbContext> _options;

    public SqliteContextFactory(string dbFile)
    {
        _options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite($"Data Source={dbFile}")
            .Options;
    }

    public AppDbContext CreateDbContext() => new(_options);
}

/// <summary>Point d'accès unique aux services et à l'utilisateur connecté.</summary>
public static class AppServices
{
    public static IDbContextFactory<AppDbContext> Factory { get; private set; } = null!;
    public static PlayerService Players { get; private set; } = null!;
    public static FavoriteService Favorites { get; private set; } = null!;
    public static NoteService Notes { get; private set; } = null!;
    public static ContactService Contacts { get; private set; } = null!;

    /// <summary>Le membre 5 remplacera TrendAdviceProvider par son fournisseur IA (une seule ligne ici).</summary>
    public static IPlayerAdviceProvider Advice { get; private set; } = null!;

    public static CurrentUser? User { get; private set; }

    public static void Initialize()
    {
        Directory.CreateDirectory(AppPaths.DataDir);
        Factory = new SqliteContextFactory(AppPaths.DbFile);

        using (var db = Factory.CreateDbContext())
        {
            db.Database.EnsureCreated();
            DbSeeder.Seed(db);
        }

        Players = new PlayerService(Factory);
        Favorites = new FavoriteService(Factory, Players);
        Notes = new NoteService(Factory);
        Contacts = new ContactService(Factory);
        Advice = new TrendAdviceProvider();
    }

    public static async Task<List<AppUser>> ListUsersAsync()
    {
        await using var db = await Factory.CreateDbContextAsync();
        return await db.Users.AsNoTracking().OrderBy(u => u.Id).ToListAsync();
    }

    public static void SignIn(AppUser user) => User = new CurrentUser(user.Id, user.DisplayName, user.Role);

    public static void SignOut() => User = null;
}
