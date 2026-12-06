using System.Security.Cryptography;

namespace FootTalent.Services;

/// <summary>Hachage PBKDF2 : on ne stocke jamais le mot de passe en clair. Format « itérations.sel.hash ».</summary>
public static class PasswordHasher
{
    private const int Iterations = 100_000;

    public static string Hash(string secret)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(secret, salt, Iterations, HashAlgorithmName.SHA256, 32);
        return $"{Iterations}.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}";
    }

    public static bool Verify(string secret, string stored)
    {
        var parts = (stored ?? "").Split('.');
        if (parts.Length != 3 || !int.TryParse(parts[0], out var iterations)) return false;
        try
        {
            var salt = Convert.FromBase64String(parts[1]);
            var expected = Convert.FromBase64String(parts[2]);
            var actual = Rfc2898DeriveBytes.Pbkdf2(secret, salt, iterations, HashAlgorithmName.SHA256, expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch (FormatException) { return false; }
    }

    /// <summary>Règle simple : 8 caractères minimum, avec au moins une lettre et un chiffre.</summary>
    public static string? CheckStrength(string password)
    {
        if (password.Length < 8) return "Le mot de passe doit contenir au moins 8 caractères.";
        if (!password.Any(char.IsLetter) || !password.Any(char.IsDigit))
            return "Le mot de passe doit contenir au moins une lettre et un chiffre.";
        return null;
    }
}
