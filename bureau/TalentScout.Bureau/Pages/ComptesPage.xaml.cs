using System.Windows;
using System.Windows.Controls;
using TalentScout.Bureau.Core.Models;
using TalentScout.Bureau.Core.Services;
using TalentScout.Bureau.Outils;

namespace TalentScout.Bureau.Pages;

/// <summary>Admin : validation des clubs et recruteurs, activation/désactivation des comptes.</summary>
public partial class ComptesPage : UserControl
{
    private bool _pret;

    public ComptesPage()
    {
        InitializeComponent();
        FiltreRole.ItemsSource = new[] { "Tous les rôles" }.Concat(Enum.GetNames<Role>()).ToList();
        FiltreRole.SelectedIndex = 0;
        _pret = true;
        Loaded += async (_, _) => await ChargerAsync();
    }

    private async Task ChargerAsync()
    {
        Role? role = FiltreRole.SelectedIndex > 0 ? Enum.Parse<Role>((string)FiltreRole.SelectedItem) : null;
        Grille.ItemsSource = await Services.Admin.ComptesAsync(Recherche.Text, role, EnAttente.IsChecked == true);
    }

    private async void Filtrer(object sender, RoutedEventArgs e)
    {
        if (_pret) await ChargerAsync();
    }

    private LigneCompte? Selection()
    {
        if (Grille.SelectedItem is LigneCompte l) return l;
        Ui.Erreur("Sélectionne d'abord un compte dans la liste.");
        return null;
    }

    private async void Valider_Click(object sender, RoutedEventArgs e)
    {
        if (Selection() is not { } l) return;
        await Services.Admin.ValiderAsync(l.Id);
        await ChargerAsync();
    }

    private async void Activer_Click(object sender, RoutedEventArgs e) => await ChangerActif(true);
    private async void Desactiver_Click(object sender, RoutedEventArgs e) => await ChangerActif(false);

    private async Task ChangerActif(bool actif)
    {
        if (Selection() is not { } l) return;
        if (!actif && !Ui.Confirmer($"Désactiver le compte de {l.Nom} ? Il ne pourra plus se connecter.")) return;
        if (await Services.Admin.ChangerActifAsync(l.Id, actif, Services.Moi!.Id) is { } erreur) Ui.Erreur(erreur);
        await ChargerAsync();
    }

    private void Email_Click(object sender, RoutedEventArgs e)
    {
        if (Selection() is not { } l) return;
        Ui.Courriel([l.Email], "éclosion — ton compte", $"Bonjour {l.Nom},\n\n\n\nL'équipe éclosion");
    }
}
