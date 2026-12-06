using System.Windows;
using System.Windows.Controls;
using FootTalent.Models;
using FootTalent.UI;

namespace FootTalent.Views;

public partial class ProfilView : EspacePageBase
{
    public ProfilView() => InitializeComponent();

    public override string PageTitle => "Mon profil";

    protected override void OnNoProfile()
    {
        Body.Visibility = Visibility.Collapsed;
        EmptyHost.Content = UiKit.EmptyState("IconPerson", "Profil introuvable",
            "Ton profil joueur n'a pas encore été créé. Demande à un recruteur de t'enregistrer.");
    }

    protected override Task OnFicheLoadedAsync(PlayerFiche fiche)
    {
        Body.Visibility = Visibility.Visible;
        EmptyHost.Content = null;

        Header.Set(fiche.Player);
        Header.Actions.Children.Clear();
        var edit = new Button { Content = "Modifier mes infos" };
        edit.Click += async (_, _) =>
        {
            if (Nav != null) await Nav.OpenAsync(new EditionView(fiche.Player.Id));
        };
        Header.Actions.Children.Add(edit);

        Details.Set(fiche.Player);
        Gallery.Set(fiche.Media);
        return Task.CompletedTask;
    }
}
