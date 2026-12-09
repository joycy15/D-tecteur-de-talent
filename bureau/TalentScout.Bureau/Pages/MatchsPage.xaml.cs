using System.Windows;
using System.Windows.Controls;
using TalentScout.Bureau.Core.Models;
using TalentScout.Bureau.Core.Services;
using TalentScout.Bureau.Fenetres;
using TalentScout.Bureau.Outils;

namespace TalentScout.Bureau.Pages;

/// <summary>Liste des matchs entre clubs, filtrable (championnat, saison, club, dates, état).</summary>
public partial class MatchsPage : UserControl
{
    private bool _pret;
    private readonly Utilisateur _moi = Services.Moi!;
    private readonly bool _mesMatchs;

    /// <param name="mesMatchs">Joueur indépendant : seulement les matchs qu'il a déclarés ou joués.</param>
    public MatchsPage(bool mesMatchs = false)
    {
        InitializeComponent();
        _mesMatchs = mesMatchs && Droits.EstJoueurIndependant(_moi);
        BoutonNouveau.Visibility = _moi.Role == Role.Club || _mesMatchs ? Visibility.Visible : Visibility.Collapsed;
        if (_mesMatchs) BoutonNouveau.Content = "+ Déclarer un match";
        Etat.ItemsSource = new[] { "Tous", "Prévu", "Terminé" };
        Etat.SelectedIndex = 0;
        Loaded += async (_, _) =>
        {
            if (!_pret)
            {
                var (competitions, saisons) = await Services.Matchs.ValeursFiltresAsync();
                Competition.ItemsSource = new[] { "Tous" }.Concat(competitions).ToList();
                Saison.ItemsSource = new[] { "Toutes" }.Concat(saisons).ToList();
                Competition.SelectedIndex = Saison.SelectedIndex = 0;
                var clubs = await Services.Auth.ClubsValidesAsync();
                clubs.Insert(0, new Club { Nom = "Tous les clubs" });
                Club.ItemsSource = clubs;
                Club.SelectedItem = clubs.FirstOrDefault(c => c.Id == _moi.ClubId && _moi.Role == Role.Club) ?? clubs[0];
                _pret = true;
            }
            await ChargerAsync();
        };
    }

    private async Task ChargerAsync()
    {
        var f = new FiltreMatchs(
            Competition.SelectedIndex > 0 ? (string)Competition.SelectedItem : null,
            Saison.SelectedIndex > 0 ? (string)Saison.SelectedItem : null,
            (Club.SelectedItem as Club) is { Id: > 0 } c ? c.Id : null,
            Du.SelectedDate is { } du ? DateOnly.FromDateTime(du) : null,
            Au.SelectedDate is { } au ? DateOnly.FromDateTime(au) : null,
            Etat.SelectedIndex switch { 1 => EtatMatch.Prevu, 2 => EtatMatch.Termine, _ => null },
            _mesMatchs ? _moi : null);
        var matchs = await Services.Matchs.ListeAsync(f);
        Grille.ItemsSource = matchs;
        Compteur.Text = $"{matchs.Count} match{(matchs.Count > 1 ? "s" : "")}";
    }

    private async void Filtrer(object sender, RoutedEventArgs e)
    {
        if (_pret) await ChargerAsync();
    }

    /// <summary>Un clic sur une carte de match ouvre son détail.</summary>
    private void Liste_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (Grille.SelectedItem is not Match m) return;
        Grille.SelectedItem = null; // permet de rouvrir le même match au retour
        MatchDetailPage.Ouvrir(m.Id);
    }

    private async void Nouveau_Click(object sender, RoutedEventArgs e)
    {
        var fenetre = new MatchEditionWindow(null) { Owner = Window.GetWindow(this) };
        if (fenetre.ShowDialog() == true && fenetre.MatchEnregistre is { } m) MatchDetailPage.Ouvrir(m.Id);
        else await ChargerAsync();
    }
}
