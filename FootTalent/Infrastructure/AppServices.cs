using FootTalent.Data;
using FootTalent.Models;
using FootTalent.Services;
using Microsoft.EntityFrameworkCore;
using TalentScout.Ai.Services;

namespace FootTalent.Infrastructure;

/// <summary>Dossier des photos de profil et connexion PostgreSQL.</summary>
public static class AppPaths
{
    public static string DataDir { get; } = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FootTalent");

    /// <summary>Photos de profil (chemin relatif stocké en base : uploads/profils/xxx.jpg).</summary>
    public static string UploadsDir => System.IO.Path.Combine(DataDir, "uploads", "profils");

    /// <summary>Base PostgreSQL « foottalent ». Peut être remplacée par la variable d'environnement FOOTTALENT_DB.</summary>
    public static string ConnectionString =>
        Environment.GetEnvironmentVariable("FOOTTALENT_DB")
        ?? "Host=localhost;Port=5432;Database=foottalent;Username=talentscout;Password=talentscout";
}

/// <summary>Remplace l'injection de dépendances de Blazor : une fabrique de DbContext créée à la main.</summary>
public sealed class PostgresContextFactory : IDbContextFactory<AppDbContext>
{
    private readonly DbContextOptions<AppDbContext> _options;

    public PostgresContextFactory(string connectionString)
    {
        _options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connectionString)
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
    public static AuthService Auth { get; private set; } = null!;
    public static ITalentAiService Ai { get; private set; } = null!;

    /// <summary>Le membre 5 remplacera TrendAdviceProvider par son fournisseur IA (une seule ligne ici).</summary>
    public static IPlayerAdviceProvider Advice { get; private set; } = null!;

    public static CurrentUser? User { get; private set; }

    public static void Initialize()
    {
        // Npgsql : accepte les dates locales (DateTime.Today) sans exiger l'UTC.
        AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);
        Directory.CreateDirectory(AppPaths.DataDir);
        Factory = new PostgresContextFactory(AppPaths.ConnectionString);

        using (var db = Factory.CreateDbContext())
        {
            db.Database.EnsureCreated();
            DbSeeder.Seed(db);
        }

        Players = new PlayerService(Factory);
        Favorites = new FavoriteService(Factory, Players);
        Notes = new NoteService(Factory);
        Contacts = new ContactService(Factory);
        Auth = new AuthService(Factory, new MailService());
        // IA : clé Gemini dans la variable d'environnement FOOTTALENT_GEMINI_KEY (sinon : message de repli sur la tendance).
        var key = Environment.GetEnvironmentVariable("FOOTTALENT_GEMINI_KEY") ?? "";
        Ai = new GeminiTalentAiService(new System.Net.Http.HttpClient(), new GeminiAiOptions { ApiKey = key });
        Advice = new AiAdviceProvider(Ai);
    }

    public static void SignIn(AppUser user) => User = new CurrentUser(user.Id, user.DisplayName, user.Role);

    public static void SignOut() => User = null;
}
