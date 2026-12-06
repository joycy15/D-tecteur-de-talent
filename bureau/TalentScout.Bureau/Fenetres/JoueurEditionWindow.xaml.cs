using System.IO;
using System.Windows;
using Microsoft.Win32;
using TalentScout.Bureau.Core.Models;
using TalentScout.Bureau.Core.Services;
using TalentScout.Bureau.Outils;

namespace TalentScout.Bureau.Fenetres;

/// <summary>Inscription ou modification d'un joueur, avec sa photo.</summary>
public partial class JoueurEditionWindow : Window
{
    private readonly Joueur _joueur;
    private byte[]? _photo;

    public JoueurEditionWindow(Joueur? existant)
    {
        InitializeComponent();
        _joueur = existant ?? new Joueur { DateNaissance = DateOnly.FromDateTime(DateTime.Today.AddYears(-17)), VisibleRecruteurs = true };
        Titre.Text = existant is null ? "Inscrire un joueur" : $"Modifier {existant.NomComplet}";
        Poste.ItemsSource = JoueurService.Postes;
        Pied.ItemsSource = new[] { "Droit", "Gauche", "Les deux" };
        Prenom.Text = _joueur.Prenom; Nom.Text = _joueur.Nom;
        Naissance.SelectedDate = _joueur.DateNaissance.ToDateTime(TimeOnly.MinValue);
        Poste.SelectedItem = _joueur.Poste; Pied.SelectedItem = _joueur.PiedFort;
        Taille.Text = _joueur.TailleCm?.ToString(); Poids.Text = _joueur.PoidsKg?.ToString();
        Numero.Text = _joueur.NumeroMaillot?.ToString(); Nationalite.Text = _joueur.Nationalite;
        Email.Text = _joueur.Email; Visible.IsChecked = _joueur.VisibleRecruteurs;
        _photo = _joueur.Photo;
        AfficherPhoto();

        var admin = Services.Moi!.Role == Role.Admin;
        BlocClub.Visibility = admin ? Visibility.Visible : Visibility.Collapsed;
        if (admin)
            Loaded += async (_, _) =>
            {
                var clubs = await Services.Auth.ClubsValidesAsync();
                Club.ItemsSource = clubs;
                Club.SelectedItem = clubs.FirstOrDefault(c => c.Id == _joueur.ClubId) ?? clubs.FirstOrDefault();
            };
    }

    private void AfficherPhoto() =>
        ApercuPhoto.Content = Ui.Avatar(_photo, string.IsNullOrWhiteSpace(Prenom.Text + Nom.Text) ? "?" : $"{Prenom.Text} {Nom.Text}", 120);

    private void Photo_Click(object sender, RoutedEventArgs e)
    {
        var dialogue = new OpenFileDialog { Title = "Photo du joueur", Filter = "Images|*.jpg;*.jpeg;*.png;*.bmp" };
        if (dialogue.ShowDialog(this) != true) return;
        var octets = File.ReadAllBytes(dialogue.FileName);
        if (octets.Length > 5_000_000) { Erreur.Text = "La photo est trop lourde (5 Mo au maximum)."; return; }
        _photo = octets;
        AfficherPhoto();
    }

    private void RetirerPhoto_Click(object sender, RoutedEventArgs e)
    {
        _photo = null;
        AfficherPhoto();
    }

    private static int? Entier(string texte) => int.TryParse(texte, out var n) ? n : null;

    private async void Enregistrer_Click(object sender, RoutedEventArgs e)
    {
        _joueur.Prenom = Prenom.Text.Trim(); _joueur.Nom = Nom.Text.Trim();
        _joueur.DateNaissance = DateOnly.FromDateTime(Naissance.SelectedDate ?? DateTime.Today);
        _joueur.Poste = Poste.SelectedItem as string ?? ""; _joueur.PiedFort = Pied.SelectedItem as string ?? "Droit";
        _joueur.TailleCm = Entier(Taille.Text); _joueur.PoidsKg = Entier(Poids.Text); _joueur.NumeroMaillot = Entier(Numero.Text);
        _joueur.Nationalite = Nationalite.Text.Trim(); _joueur.Email = Email.Text;
        _joueur.VisibleRecruteurs = Visible.IsChecked == true; _joueur.Photo = _photo;
        if (Club.SelectedItem is Club c) _joueur.ClubId = c.Id;
        _joueur.Club = null; _joueur.Participations = []; _joueur.Tests = [];

        var erreur = await Services.Joueurs.EnregistrerAsync(_joueur, Services.Moi!);
        if (erreur is not null) { Erreur.Text = erreur; return; }
        DialogResult = true;
    }
}
