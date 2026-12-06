using System.Windows.Controls;
using FootTalent.Infrastructure;
using FootTalent.Models;
using FootTalent.Services;

namespace FootTalent.UI;

/// <summary>Navigation entre les écrans (implémentée par la fenêtre principale).</summary>
public interface INavigator
{
    /// <summary>Ouvre un écran ; replaceCurrent = true → l'écran actuel ne reste pas dans l'historique.</summary>
    Task OpenAsync(PageBase page, bool replaceCurrent = false);

    /// <summary>Revient à l'écran précédent.</summary>
    Task BackAsync();
}

/// <summary>Classe commune à tous les écrans (équivalent des pages Blazor).</summary>
public class PageBase : UserControl
{
    public INavigator? Nav { get; set; }

    /// <summary>Titre affiché dans la barre du haut.</summary>
    public virtual string PageTitle => "";

    /// <summary>Charge les données de l'écran (appelée à chaque affichage).</summary>
    public virtual Task LoadAsync() => Task.CompletedTask;

    protected static CurrentUser Me => AppServices.User!;
}

/// <summary>Base des écrans de l'espace joueur : charge la fiche du joueur connecté.</summary>
public class EspacePageBase : PageBase
{
    protected PlayerFiche? Fiche { get; private set; }

    public override async Task LoadAsync()
    {
        var player = await AppServices.Players.GetByUserIdAsync(Me.Id);
        Fiche = player == null ? null : await AppServices.Players.GetFicheAsync(player.Id);

        if (Fiche == null) OnNoProfile();
        else await OnFicheLoadedAsync(Fiche);
    }

    /// <summary>Aucun profil joueur n'est lié à ce compte.</summary>
    protected virtual void OnNoProfile() { }

    protected virtual Task OnFicheLoadedAsync(PlayerFiche fiche) => Task.CompletedTask;
}
