using System.Text.Json;

namespace TalentScout.Bureau.Core;

/// <summary>
/// Réglages lus dans appsettings.json (à côté du .exe).
/// Toutes les installations doivent pointer vers la MÊME base PostgreSQL centrale.
/// Les variables d'environnement TALENTSCOUT_DB et GEMINI_API_KEY ont la priorité.
/// </summary>
public sealed class Configuration
{
    public string ChaineConnexion { get; init; } =
        "Host=localhost;Port=5432;Database=talentscout_bureau;Username=talentscout;Password=talentscout";
    public string GeminiCle { get; init; } = "";
    public string GeminiModele { get; init; } = "gemini-flash-latest";

    public static Configuration Charger(string? dossier = null)
    {
        var fichier = Path.Combine(dossier ?? AppContext.BaseDirectory, "appsettings.json");
        string? chaine = null, cle = null, modele = null;
        if (File.Exists(fichier))
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(fichier));
            var racine = doc.RootElement;
            chaine = Lire(racine, "ConnectionStrings", "Central");
            cle = Lire(racine, "Gemini", "ApiKey");
            modele = Lire(racine, "Gemini", "Model");
        }
        var defaut = new Configuration();
        return new Configuration
        {
            ChaineConnexion = Env("TALENTSCOUT_DB") ?? LireConnexionUtilisateur() ?? Vide(chaine) ?? defaut.ChaineConnexion,
            GeminiCle = Env("GEMINI_API_KEY") ?? LireCleUtilisateur() ?? Vide(cle) ?? "",
            GeminiModele = Vide(modele) ?? defaut.GeminiModele,
        };
    }

    /// <summary>Connexion saisie dans l'appli au premier lancement (propre à ce PC, hors du dépôt).</summary>
    public static readonly string FichierConnexion = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TalentScout", "connexion.txt");

    /// <summary>Clé Gemini saisie dans « Paramètres » (propre à ce PC, jamais dans git).</summary>
    public static readonly string FichierGemini = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TalentScout", "gemini.txt");

    private static string? LireCleUtilisateur() =>
        File.Exists(FichierGemini) ? Vide(File.ReadAllText(FichierGemini).Trim()) : null;

    /// <summary>Enregistre (ou efface si vide) la clé Gemini de ce PC.</summary>
    public static void EnregistrerCleGemini(string? cle)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FichierGemini)!);
        if (string.IsNullOrWhiteSpace(cle)) { if (File.Exists(FichierGemini)) File.Delete(FichierGemini); }
        else File.WriteAllText(FichierGemini, cle.Trim());
    }

    private static string? LireConnexionUtilisateur() =>
        File.Exists(FichierConnexion) ? Vide(File.ReadAllText(FichierConnexion).Trim()) : null;

    public static void EnregistrerConnexion(string chaine)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FichierConnexion)!);
        File.WriteAllText(FichierConnexion, chaine);
    }

    private static string? Lire(JsonElement racine, string section, string cle) =>
        racine.TryGetProperty(section, out var s) && s.TryGetProperty(cle, out var v) ? v.GetString() : null;
    private static string? Env(string nom) => Vide(Environment.GetEnvironmentVariable(nom));
    private static string? Vide(string? s) => string.IsNullOrWhiteSpace(s) ? null : s;
}
