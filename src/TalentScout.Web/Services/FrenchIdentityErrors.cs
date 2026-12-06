using Microsoft.AspNetCore.Identity;

namespace TalentScout.Web.Services;

/// <summary>Messages d'erreur d'Identity en français.</summary>
public sealed class FrenchIdentityErrors : IdentityErrorDescriber
{
    public override IdentityError DefaultError() => new() { Code = nameof(DefaultError), Description = "Une erreur est survenue." };
    public override IdentityError DuplicateEmail(string email) => new() { Code = nameof(DuplicateEmail), Description = "Un compte existe déjà avec cette adresse e-mail." };
    public override IdentityError DuplicateUserName(string userName) => new() { Code = nameof(DuplicateUserName), Description = "Un compte existe déjà avec cette adresse e-mail." };
    public override IdentityError InvalidEmail(string? email) => new() { Code = nameof(InvalidEmail), Description = "Adresse e-mail invalide." };
    public override IdentityError InvalidToken() => new() { Code = nameof(InvalidToken), Description = "Ce lien est invalide ou a expiré." };
    public override IdentityError PasswordTooShort(int length) => new() { Code = nameof(PasswordTooShort), Description = $"{length} caractères au minimum" };
    public override IdentityError PasswordRequiresDigit() => new() { Code = nameof(PasswordRequiresDigit), Description = "un chiffre" };
    public override IdentityError PasswordRequiresLower() => new() { Code = nameof(PasswordRequiresLower), Description = "une minuscule" };
    public override IdentityError PasswordRequiresUpper() => new() { Code = nameof(PasswordRequiresUpper), Description = "une majuscule" };
    public override IdentityError PasswordRequiresNonAlphanumeric() => new() { Code = nameof(PasswordRequiresNonAlphanumeric), Description = "un caractère spécial (par exemple ! ou ?)" };
    public override IdentityError PasswordMismatch() => new() { Code = nameof(PasswordMismatch), Description = "Mot de passe incorrect." };

    /// <summary>Un seul message lisible : les règles de mot de passe sont regroupées dans une phrase.</summary>
    public static string Format(IEnumerable<IdentityError> errors)
    {
        var liste = errors.ToList();
        var regles = liste.Where(e => e.Code.StartsWith("Password") && e.Code != nameof(IdentityErrorDescriber.PasswordMismatch)).Select(e => e.Description).ToList();
        var autres = liste.Where(e => !regles.Contains(e.Description)).Select(e => e.Description);
        var messages = autres.ToList();
        if (regles.Count > 0) messages.Insert(0, "Mot de passe trop faible. Il faut : " + string.Join(", ", regles) + ".");
        return string.Join(" ", messages);
    }
}
