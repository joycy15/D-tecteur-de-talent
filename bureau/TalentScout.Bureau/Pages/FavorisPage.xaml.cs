using System.Windows;
using System.Windows.Controls;
using TalentScout.Bureau.Core.Services;

namespace TalentScout.Bureau.Pages;

/// <summary>Recruteur : joueurs suivis et notes privées.</summary>
public partial class FavorisPage : UserControl
{
    private readonly int _moi = Services.Moi!.Id;

    public FavorisPage()
    {
        InitializeComponent();
        Loaded += async (_, _) => await ChargerAsync();
    }

    private async Task ChargerAsync() => Grille.ItemsSource = await Services.Propositions.FavorisAsync(_moi);

    private LigneFavori? Selection => Grille.SelectedItem as LigneFavori;

    private void Grille_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        Detail.IsEnabled = Selection is not null;
        Note.Text = Selection?.NotePrivee ?? "";
    }

    private async void Enregistrer_Click(object sender, RoutedEventArgs e)
    {
        if (Selection is not { } f) return;
        await Services.Propositions.EnregistrerNoteAsync(f.Id, _moi, Note.Text);
        await ChargerAsync();
    }

    private async void Retirer_Click(object sender, RoutedEventArgs e)
    {
        if (Selection is not { } f) return;
        await Services.Propositions.BasculerFavoriAsync(_moi, f.JoueurId);
        await ChargerAsync();
    }

    private void Fiche_Click(object sender, RoutedEventArgs e)
    {
        if (Selection is { } f) FicheJoueurPage.Ouvrir(f.JoueurId);
    }
}
