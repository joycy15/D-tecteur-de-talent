namespace FootTalent.Models;

// ===== PARTIE MEMBRE 1 (version minimale pour que ton module tourne seul) =====
// Quand le membre 1 livre sa vraie table Utilisateurs, remplace cette classe par la sienne
// (garde juste : Id, DisplayName/Email, Role, IsValidated).
public class AppUser
{
    public int Id { get; set; }
    public string Email { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string Role { get; set; } = AppRoles.Joueur;

    /// <summary>Compte recruteur validé par l'administrateur.</summary>
    public bool IsValidated { get; set; } = true;

    /// <summary>Compte actif. Un administrateur peut le désactiver : la connexion est alors refusée.</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>Mot de passe haché (jamais en clair).</summary>
    public string PasswordHash { get; set; } = "";

    /// <summary>Code de réinitialisation du mot de passe (haché), valable quelques minutes.</summary>
    public string? ResetCodeHash { get; set; }
    public DateTime? ResetExpiresAt { get; set; }
    public int ResetAttempts { get; set; }
}

public static class AppRoles
{
    public const string Joueur = "Joueur";
    public const string Recruteur = "Recruteur";
    public const string Admin = "Admin";
}
