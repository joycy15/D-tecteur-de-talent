using Microsoft.EntityFrameworkCore;
using TalentScout.Bureau.Core;
using TalentScout.Bureau.Core.Data;
using TalentScout.Bureau.Core.Models;
using TalentScout.Bureau.Core.Services;

namespace TalentScout.Bureau;

/// <summary>Point d'accès unique aux services (créés une fois au démarrage).</summary>
public static class Services
{
    public static Configuration Config { get; private set; } = new();
    public static Func<AppDbContext> Db { get; private set; } = null!;
    public static AuthService Auth { get; private set; } = null!;
    public static AdminService Admin { get; private set; } = null!;
    public static JoueurService Joueurs { get; private set; } = null!;
    public static MatchService Matchs { get; private set; } = null!;
    public static ClassementService Classement { get; private set; } = null!;
    public static PropositionService Propositions { get; private set; } = null!;
    public static IaService Ia { get; private set; } = null!;
    public static AssistantService Assistant { get; private set; } = null!;

    /// <summary>Utilisateur connecté (null avant la connexion).</summary>
    public static Utilisateur? Moi { get; set; }

    public static async Task InitialiserAsync(string? chaine = null)
    {
        Config = Configuration.Charger();
        if (chaine is not null) Config = new Configuration { ChaineConnexion = chaine, GeminiCle = Config.GeminiCle, GeminiModele = Config.GeminiModele };
        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(Config.ChaineConnexion, o => o.CommandTimeout(60)).Options;
        Db = () => new AppDbContext(options);
        await using (var ctx = Db()) await DonneesDemo.InitialiserAsync(ctx);
        Auth = new AuthService(Db);
        Admin = new AdminService(Db);
        Joueurs = new JoueurService(Db);
        Matchs = new MatchService(Db);
        Classement = new ClassementService(Db);
        Propositions = new PropositionService(Db);
        RechargerIa();
    }

    /// <summary>Relit la clé Gemini (après « Paramètres ») et recrée les services IA.</summary>
    public static void RechargerIa()
    {
        var lu = Configuration.Charger();
        Config = new Configuration { ChaineConnexion = Config.ChaineConnexion, GeminiCle = lu.GeminiCle, GeminiModele = lu.GeminiModele };
        Ia = new IaService(Config);
        Assistant = new AssistantService(Ia, Joueurs, Matchs, Classement);
    }
}
