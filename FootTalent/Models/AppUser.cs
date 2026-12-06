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
}

public static class AppRoles
{
    public const string Joueur = "Joueur";
    public const string Recruteur = "Recruteur";
    public const string Admin = "Admin";
}
