using System.Security.Cryptography;

namespace TalentScout.Bureau.Core.Services;

/// <summary>Hachage PBKDF2 (SHA-256, 100 000 itérations, sel aléatoire). Le mot de passe n'est jamais stocké en clair.</summary>
public static class MotDePasse
{
    private const int Iterations = 100_000;

    public static string Hacher(string motDePasse)
    {
        var sel = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(motDePasse, sel, Iterations, HashAlgorithmName.SHA256, 32);
        return $"{Iterations}.{Convert.ToBase64String(sel)}.{Convert.ToBase64String(hash)}";
    }

    public static bool Verifier(string motDePasse, string stocke)
    {
        var parties = stocke.Split('.');
        if (parties.Length != 3 || !int.TryParse(parties[0], out var iterations)) return false;
        var sel = Convert.FromBase64String(parties[1]);
        var attendu = Convert.FromBase64String(parties[2]);
        var hash = Rfc2898DeriveBytes.Pbkdf2(motDePasse, sel, iterations, HashAlgorithmName.SHA256, attendu.Length);
        return CryptographicOperations.FixedTimeEquals(hash, attendu);
    }

    /// <summary>Au moins 8 caractères, une lettre et un chiffre.</summary>
    public static string? ErreurRobustesse(string motDePasse) =>
        motDePasse.Length < 8 || !motDePasse.Any(char.IsLetter) || !motDePasse.Any(char.IsDigit)
            ? "Le mot de passe doit faire au moins 8 caractères avec au moins une lettre et un chiffre."
            : null;
}
