using FootTalent.Models;

namespace FootTalent.Services;

/// <summary>Utilisateur connecté (id, nom, rôle). Rempli par la connexion ; celle du membre 1 la remplacera.</summary>
public record CurrentUser(int Id, string Name, string Role)
{
    public bool IsPlayer => Role == AppRoles.Joueur;
    public bool IsRecruiter => Role == AppRoles.Recruteur;
    public bool IsAdmin => Role == AppRoles.Admin;

    /// <summary>Recruteurs et administrateurs : favoris, notes, contact, création de joueurs, fiche IA.</summary>
    public bool CanScout => IsRecruiter || IsAdmin;
}
