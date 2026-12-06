using System.Security.Claims;
using TalentScout.Web.Data;
using TalentScout.Web.Models;

namespace TalentScout.Web.Services;

/// <summary>
/// Règles d'accès de l'application.
/// Joueur : sa propre fiche uniquement (profil, matchs, médias).
/// Recruteur : tous les joueurs en lecture, favoris, notes, contacts ; il modifie seulement les fiches qu'il a créées.
/// Admin : accès total.
/// </summary>
public static class Droits
{
    public static string? Id(ClaimsPrincipal u) => u.FindFirstValue(ClaimTypes.NameIdentifier);
    public static bool EstAdmin(ClaimsPrincipal u) => u.IsInRole(Roles.Admin);
    public static bool EstRecruteur(ClaimsPrincipal u) => u.IsInRole(Roles.Recruteur);
    public static bool EstJoueur(ClaimsPrincipal u) => u.IsInRole(Roles.Joueur);

    /// <summary>Recruteurs et administrateurs : parcourir tous les joueurs, favoris, notes, contacts.</summary>
    public static bool PeutSuivre(ClaimsPrincipal u) => EstAdmin(u) || EstRecruteur(u);

    public static bool PeutModifier(ClaimsPrincipal u, Joueur j)
    {
        var id = Id(u);
        if (id is null) return false;
        return EstAdmin(u)
            || (EstJoueur(u) && j.UserId == id)
            || (EstRecruteur(u) && j.CreeParId == id);
    }
}
