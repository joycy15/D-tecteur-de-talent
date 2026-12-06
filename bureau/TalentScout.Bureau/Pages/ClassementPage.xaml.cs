using System.Windows;
using System.Windows.Controls;
using TalentScout.Bureau.Core.Models;
using TalentScout.Bureau.Core.Services;
using TalentScout.Bureau.Outils;

namespace TalentScout.Bureau.Pages;

/// <summary>Classement par score talent : toute la base ou un club, filtré par poste et par âge.</summary>
public partial class ClassementPage : UserControl
{
    private bool _pret;
    private readonly Utilisateur _moi = Services.Moi!;

    public ClassementPage()
    {
        InitializeComponent();
        Poste.ItemsSource = new[] { "Tous" }.Concat(JoueurService.Postes).ToList();
        Poste.SelectedIndex = 0;
        Loaded += async (_, _) =>
        {
            if (!_pret)
            {
                var clubs = await Services.Auth.ClubsValidesAsync();
                clubs.Insert(0, new Club { Nom = "Toute la base" });
                Perimetre.ItemsSource = clubs;
                Perimetre.SelectedItem = clubs.FirstOrDefault(c => c.Id == _moi.ClubId && _moi.Role == Role.Club) ?? clubs[0];
                _pret = true;
            }
            await ChargerAsync();
        };
    }

    private async Task ChargerAsync()
    {
        var f = new FiltreClassement((Perimetre.SelectedItem as Club) is { Id: > 0 } c ? c.Id : null,
            Poste.SelectedIndex > 0 ? (string)Poste.SelectedItem : null,
            int.TryParse(AgeMin.Text, out var min) ? min : null, int.TryParse(AgeMax.Text, out var max) ? max : null,
            SeulementVisibles: _moi.Role == Role.Recruteur);
        var lignes = await Services.Classement.ClassementAsync(_moi, f);
        if (double.TryParse(ScoreMin.Text, out var scoreMin)) lignes = lignes.Where(l => l.Talent >= scoreMin).ToList();
        Grille.ItemsSource = lignes;
        if (_moi.JoueurId is { } id) Grille.SelectedItem = lignes.FirstOrDefault(l => l.JoueurId == id);
    }

    private async void Filtrer(object sender, RoutedEventArgs e)
    {
        if (_pret) await ChargerAsync();
    }

    private void Ouvrir_Click(object sender, RoutedEventArgs e)
    {
        if (Grille.SelectedItem is LigneClassement l) FicheJoueurPage.Ouvrir(l.JoueurId);
        else if (sender is Button) Ui.Erreur("Sélectionne un joueur.");
    }
}
