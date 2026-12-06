using Microsoft.AspNetCore.Identity;

namespace TalentScout.Web.Data;

public class ApplicationUser : IdentityUser
{
    public string NomAffiche { get; set; } = "";

    /// <summary>Compte actif. Un administrateur peut le désactiver : la connexion est alors refusée.</summary>
    public bool Actif { get; set; } = true;

    /// <summary>Recruteur validé par un administrateur (obligatoire pour demander un contact).</summary>
    public bool Valide { get; set; } = true;
}
