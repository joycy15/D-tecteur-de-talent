using System.Windows;
using System.Windows.Controls;
using TalentScout.Bureau.Core.Models;
using TalentScout.Bureau.Core.Services;
using TalentScout.Bureau.Fenetres;
using TalentScout.Bureau.Outils;

namespace TalentScout.Bureau.Pages;

/// <summary>Liste des joueurs : l'effectif pour un club, les joueurs visibles pour un recruteur, tous pour l'admin.</summary>
public partial class JoueursPage : UserControl
{
    private bool _pret;
    private readonly Utilisateur _moi = Services.Moi!;
    private readonly bool _monEffectif;

    public JoueursPage(bool monEffectif = false)
    {
        InitializeComponent();
        _monEffectif = monEffectif;
        Poste.ItemsSource = new[] { "Tous" }.Concat(JoueurService.Postes).ToList();
        Poste.SelectedIndex = 0;
        BoutonAjouter.Visibility = _moi.Role is Role.Club or Role.Admin ? Visibility.Visible : Visibility.Collapsed;
        BoutonResumeIa.Visibility = monEffectif ? Visibility.Visible : Visibility.Collapsed;
        BlocClub.Visibility = monEffectif ? Visibility.Collapsed : Visibility.Visible;
        Loaded += async (_, _) =>
        {
            if (!_pret)
            {
                var clubs = await Services.Auth.ClubsValidesAsync();
                clubs.Insert(0, new Club { Nom = "Tous les clubs" });
                Club.ItemsSource = clubs;
                Club.SelectedIndex = 0;
                _pret = true;
            }
            await ChargerAsync();
        };
    }

    private async Task ChargerAsync()
    {
        int? clubId = _monEffectif ? _moi.ClubId : (Club.SelectedItem as Club) is { Id: > 0 } c ? c.Id : null;
        var filtre = new FiltreJoueurs(clubId, Recherche.Text, Poste.SelectedIndex > 0 ? (string)Poste.SelectedItem : null,
            int.TryParse(AgeMin.Text, out var min) ? min : null, int.TryParse(AgeMax.Text, out var max) ? max : null);
        Grille.ItemsSource = await Services.Joueurs.ListeAsync(_moi, filtre);
    }

    private async void Filtrer(object sender, RoutedEventArgs e)
    {
        if (_pret) await ChargerAsync();
    }

    private void Ouvrir_Click(object sender, RoutedEventArgs e)
    {
        if (Grille.SelectedItem is Joueur j) FicheJoueurPage.Ouvrir(j.Id);
        else if (sender is Button) Ui.Erreur("Sélectionne un joueur dans la liste.");
    }

    private async void ResumeIa_Click(object sender, RoutedEventArgs e)
    {
        var effectif = await Services.Classement.ClassementAsync(_moi, new FiltreClassement(_moi.ClubId));
        Ui.AfficherIa($"Résumé de l'effectif — {_moi.Club?.Nom}",
            await Ui.AvecAttente(() => Services.Ia.ResumeEffectifAsync(_moi.Club?.Nom ?? "", effectif)));
    }

    private async void Ajouter_Click(object sender, RoutedEventArgs e)
    {
        var fenetre = new JoueurEditionWindow(null) { Owner = Window.GetWindow(this) };
        if (fenetre.ShowDialog() == true) await ChargerAsync();
    }
}
