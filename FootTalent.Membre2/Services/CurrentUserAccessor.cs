using System.Security.Claims;
using FootTalent.Models;
using Microsoft.AspNetCore.Components.Authorization;

namespace FootTalent.Services;

public record CurrentUser(int Id, string Name, string Role)
{
    public bool IsPlayer => Role == AppRoles.Joueur;
    public bool IsRecruiter => Role == AppRoles.Recruteur;
    public bool IsAdmin => Role == AppRoles.Admin;
}

/// <summary>
/// Donne l'utilisateur connecté. Fonctionne avec la connexion du membre 1 tant que son cookie
/// contient les claims NameIdentifier (= Id de l'utilisateur), Name et Role.
/// </summary>
public class CurrentUserAccessor(AuthenticationStateProvider provider)
{
    public async Task<CurrentUser?> GetAsync()
    {
        var state = await provider.GetAuthenticationStateAsync();
        var user = state.User;
        if (user.Identity?.IsAuthenticated != true) return null;

        var idText = user.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(idText, out var id)) return null;

        return new CurrentUser(id, user.Identity.Name ?? "", user.FindFirstValue(ClaimTypes.Role) ?? "");
    }
}
