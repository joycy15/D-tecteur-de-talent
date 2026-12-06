using System.Security.Cryptography;
using FootTalent.Data;
using FootTalent.Models;
using Microsoft.EntityFrameworkCore;

namespace FootTalent.Services;

public enum LoginStatus { Ok, Invalid, Disabled }

public record LoginResult(LoginStatus Status, AppUser? User)
{
    public string Message => Status switch
    {
        LoginStatus.Disabled => "Ce compte a été désactivé par un administrateur. Contactez-le pour le réactiver.",
        LoginStatus.Invalid => "E-mail ou mot de passe incorrect.",
        _ => ""
    };
}

/// <summary>Connexion, inscription, mot de passe oublié et gestion des comptes par l'administrateur.</summary>
public class AuthService(IDbContextFactory<AppDbContext> factory, MailService mail)
{
    public const string DisabledMessage = "Votre compte a été désactivé par un administrateur. Vous avez été déconnecté.";
    private const int ResetMinutes = 15;
    private const int MaxResetAttempts = 5;

    private static string Norm(string? email) => (email ?? "").Trim().ToLowerInvariant();

    // ---------- Connexion ----------
    public async Task<LoginResult> LoginAsync(string? email, string? password)
    {
        await using var db = await factory.CreateDbContextAsync();
        var key = Norm(email);
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == key);
        if (user == null || string.IsNullOrEmpty(password) || !PasswordHasher.Verify(password, user.PasswordHash))
            return new LoginResult(LoginStatus.Invalid, null);
        // Le mot de passe est juste : on peut dire clairement que le compte est désactivé.
        if (!user.IsActive) return new LoginResult(LoginStatus.Disabled, null);
        return new LoginResult(LoginStatus.Ok, user);
    }

    /// <summary>Vérifie qu'un utilisateur déjà connecté est toujours actif (désactivation pendant sa session).</summary>
    public async Task<bool> IsStillActiveAsync(int userId)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Users.AsNoTracking().AnyAsync(u => u.Id == userId && u.IsActive);
    }

    // ---------- Inscription ----------
    public async Task<(bool Ok, string Message)> RegisterAsync(string name, string email, string password, string role)
    {
        name = (name ?? "").Trim();
        email = Norm(email);
        if (name.Length < 2) return (false, "Indiquez votre nom.");
        if (!System.Text.RegularExpressions.Regex.IsMatch(email, @"^[^@\s]+@[^@\s]+\.[^@\s]+$"))
            return (false, "Adresse e-mail invalide.");
        if (role != AppRoles.Joueur && role != AppRoles.Recruteur) return (false, "Rôle invalide.");
        if (PasswordHasher.CheckStrength(password) is { } weak) return (false, weak);

        await using var db = await factory.CreateDbContextAsync();
        if (await db.Users.AnyAsync(u => u.Email.ToLower() == email))
            return (false, "Un compte existe déjà avec cette adresse e-mail.");

        var user = new AppUser
        {
            Email = email, DisplayName = name, Role = role,
            PasswordHash = PasswordHasher.Hash(password),
            IsValidated = role != AppRoles.Recruteur   // un recruteur doit être validé par l'admin
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();

        if (role == AppRoles.Joueur)
        {
            db.Players.Add(new Player { UserId = user.Id, Name = name, Age = 16 });
            await db.SaveChangesAsync();
        }
        return (true, role == AppRoles.Recruteur
            ? "Compte créé. Un administrateur doit le valider avant que vous puissiez contacter des joueurs."
            : "Compte créé. Vous pouvez vous connecter.");
    }

    // ---------- Mot de passe oublié ----------
    /// <summary>
    /// Génère un code à 6 chiffres valable 15 minutes. Si le SMTP est configuré, il est envoyé par e-mail ;
    /// sinon (démonstration) il est renvoyé dans <c>DemoCode</c> pour être affiché à l'écran.
    /// </summary>
    public async Task<(string Message, string? DemoCode)> RequestResetAsync(string? email)
    {
        const string generic = "Si cette adresse correspond à un compte actif, un code de réinitialisation a été envoyé.";
        await using var db = await factory.CreateDbContextAsync();
        var key = Norm(email);
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == key && u.IsActive);
        if (user == null) return (generic, null);

        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        user.ResetCodeHash = PasswordHasher.Hash(code);
        user.ResetExpiresAt = DateTime.UtcNow.AddMinutes(ResetMinutes);
        user.ResetAttempts = 0;
        await db.SaveChangesAsync();

        if (!mail.IsConfigured)
            return ("Mode démonstration (aucun serveur d'e-mail configuré) : voici votre code.", code);

        await mail.SendAsync(user.Email, "FootTalent — réinitialisation du mot de passe",
            $"Votre code de réinitialisation : {code}\nIl est valable {ResetMinutes} minutes.");
        return (generic, null);
    }

    public async Task<(bool Ok, string Message)> ResetPasswordAsync(string? email, string? code, string newPassword)
    {
        if (PasswordHasher.CheckStrength(newPassword) is { } weak) return (false, weak);

        await using var db = await factory.CreateDbContextAsync();
        var key = Norm(email);
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == key && u.IsActive);
        const string invalid = "Code invalide ou expiré.";
        if (user?.ResetCodeHash == null || user.ResetExpiresAt < DateTime.UtcNow || user.ResetAttempts >= MaxResetAttempts)
            return (false, invalid);

        if (!PasswordHasher.Verify((code ?? "").Trim(), user.ResetCodeHash))
        {
            user.ResetAttempts++;
            await db.SaveChangesAsync();
            return (false, invalid);
        }

        user.PasswordHash = PasswordHasher.Hash(newPassword);
        user.ResetCodeHash = null;
        user.ResetExpiresAt = null;
        user.ResetAttempts = 0;
        await db.SaveChangesAsync();
        return (true, "Mot de passe modifié. Vous pouvez vous connecter.");
    }

    // ---------- Administration des comptes ----------
    public async Task<List<AppUser>> ListUsersAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Users.AsNoTracking().OrderBy(u => u.Role).ThenBy(u => u.DisplayName).ToListAsync();
    }

    public async Task<(bool Ok, string Message)> SetActiveAsync(int adminId, int userId, bool active)
    {
        await using var db = await factory.CreateDbContextAsync();
        var admin = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == adminId && u.Role == AppRoles.Admin && u.IsActive);
        if (admin == null) return (false, "Action réservée aux administrateurs.");
        if (adminId == userId && !active) return (false, "Vous ne pouvez pas désactiver votre propre compte.");
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId);
        if (user == null) return (false, "Utilisateur introuvable.");
        user.IsActive = active;
        await db.SaveChangesAsync();
        return (true, active ? $"{user.DisplayName} peut de nouveau se connecter." : $"{user.DisplayName} ne peut plus se connecter.");
    }

    public async Task<bool> ValidateRecruiterAsync(int adminId, int userId)
    {
        await using var db = await factory.CreateDbContextAsync();
        if (!await db.Users.AnyAsync(u => u.Id == adminId && u.Role == AppRoles.Admin && u.IsActive)) return false;
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId && u.Role == AppRoles.Recruteur);
        if (user == null) return false;
        user.IsValidated = true;
        await db.SaveChangesAsync();
        return true;
    }
}
