using FootTalent.Models;
using FootTalent.Services;
using Microsoft.AspNetCore.Components;

namespace FootTalent.Components.Pages.Espace;

/// <summary>Classe commune aux pages de l'espace joueur : charge la fiche du joueur connecté.</summary>
public abstract class EspaceBase : ComponentBase
{
    [Inject] protected PlayerService Players { get; set; } = default!;
    [Inject] protected CurrentUserAccessor Auth { get; set; } = default!;

    protected PlayerFiche? Fiche;
    protected bool Loading = true;
    protected bool HasNoProfile;

    protected override async Task OnInitializedAsync()
    {
        var me = await Auth.GetAsync();
        var player = me == null ? null : await Players.GetByUserIdAsync(me.Id);

        if (player == null) HasNoProfile = true;
        else Fiche = await Players.GetFicheAsync(player.Id);

        if (Fiche != null) await OnFicheLoadedAsync();
        Loading = false;
    }

    protected virtual Task OnFicheLoadedAsync() => Task.CompletedTask;
}
