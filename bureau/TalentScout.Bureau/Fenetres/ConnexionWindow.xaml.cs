using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TalentScout.Bureau.Core.Models;
using TalentScout.Bureau.Core.Services;

namespace TalentScout.Bureau.Fenetres;

public partial class ConnexionWindow : Window
{
    public ConnexionWindow()
    {
        InitializeComponent();
        Outils.Ecran.Ajuster(this, agrandirSiPetit: false);
        Loaded += async (_, _) =>
        {
            var clubs = await Services.Auth.ClubsValidesAsync();
            clubs.Insert(0, new Club { Id = 0, Nom = "Indépendant" });
            ClubRecruteur.ItemsSource = clubs;
            ClubRecruteur.SelectedIndex = 0;
            PosteInscription.ItemsSource = JoueurService.Postes;
            PosteInscription.SelectedIndex = 2; // Milieu
            Email.Focus();
        };
        // Fermer l'écran de connexion sans se connecter quitte l'application.
        Closed += (_, _) => { if (Services.Moi is null) Application.Current.Shutdown(); };
    }

    private void ChangerOnglet(object sender, RoutedEventArgs e)
    {
        if (PanneauConnexion is null) return;
        var connexion = OngletConnexion.IsChecked == true;
        PanneauConnexion.Visibility = connexion ? Visibility.Visible : Visibility.Collapsed;
        PanneauInscription.Visibility = connexion ? Visibility.Collapsed : Visibility.Visible;
        Message.Text = "";
        SousTitre.Text = connexion ? "Connecte-toi à ton espace" : "Crée ton compte";
        RoleInscription_SelectionChanged(this, null!);
    }

    private void VersInscription_Click(object sender, RoutedEventArgs e) => OngletInscription.IsChecked = true;
    private void VersConnexion_Click(object sender, RoutedEventArgs e) => OngletConnexion.IsChecked = true;

    /// <summary>Afficher / masquer le mot de passe.</summary>
    private void Oeil_Click(object sender, RoutedEventArgs e)
    {
        var afficher = MotDePasseVisible.Visibility != Visibility.Visible;
        if (afficher) MotDePasseVisible.Text = MotDePasse.Password; else MotDePasse.Password = MotDePasseVisible.Text;
        MotDePasseVisible.Visibility = afficher ? Visibility.Visible : Visibility.Collapsed;
        MotDePasse.Visibility = afficher ? Visibility.Collapsed : Visibility.Visible;
        BoutonOeil.Content = afficher ? "\uED1A" : "\uE7B3";
        BoutonOeil.ToolTip = afficher ? "Masquer le mot de passe" : "Afficher le mot de passe";
    }

    private string MotDePasseSaisi => MotDePasseVisible.Visibility == Visibility.Visible ? MotDePasseVisible.Text : MotDePasse.Password;

    private Role RoleChoisi => Enum.Parse<Role>((string)((ComboBoxItem)RoleInscription.SelectedItem).Tag);

    private void RoleInscription_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ChampsClub is null) return;
        var role = RoleChoisi;
        ChampsJoueur.Visibility = role == Role.Joueur ? Visibility.Visible : Visibility.Collapsed;
        ChampsClub.Visibility = role == Role.Club ? Visibility.Visible : Visibility.Collapsed;
        ChampsRecruteur.Visibility = role == Role.Recruteur ? Visibility.Visible : Visibility.Collapsed;
        AideRole.Text = role switch
        {
            Role.Joueur => "Si ton club t'a déjà inscrit, utilise le même e-mail (ta fiche sera reliée). Sinon, ta fiche est créée sans club.",
            Role.Club => "Ton club sera visible après validation par l'administrateur.",
            _ => "Ton compte recruteur sera actif après validation par l'administrateur.",
        };
    }

    private void MotDePasse_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) Connexion_Click(sender, e);
    }

    private async void Connexion_Click(object sender, RoutedEventArgs e)
    {
        BoutonConnexion.IsEnabled = false;
        Message.Foreground = (System.Windows.Media.Brush)FindResource("BleuVif");
        var r = await Services.Auth.ConnexionAsync(Email.Text, MotDePasseSaisi);
        BoutonConnexion.IsEnabled = true;
        if (!r.Ok) { Message.Text = r.Erreur; return; }
        if (r.Valeur!.DoitChangerMotDePasse)
        {
            // Compte créé par le club : le joueur choisit son mot de passe avant d'entrer.
            _aChanger = r.Valeur;
            PanneauConnexion.Visibility = Visibility.Collapsed;
            PanneauNouveauMotDePasse.Visibility = Visibility.Visible;
            SousTitre.Text = "Choisis ton mot de passe";
            Message.Text = "";
            NouveauMotDePasse.Focus();
            return;
        }
        Ouvrir(r.Valeur);
    }

    private Utilisateur? _aChanger;

    private async void NouveauMotDePasse_Click(object sender, RoutedEventArgs e)
    {
        if (_aChanger is null) return;
        BoutonNouveauMotDePasse.IsEnabled = false;
        var erreur = await Services.Auth.DefinirMotDePasseAsync(_aChanger.Id, NouveauMotDePasse.Password, ConfirmationMotDePasse.Password);
        BoutonNouveauMotDePasse.IsEnabled = true;
        if (erreur is not null)
        {
            Message.Foreground = (System.Windows.Media.Brush)FindResource("BleuVif");
            Message.Text = erreur;
            return;
        }
        _aChanger.DoitChangerMotDePasse = false;
        Ouvrir(_aChanger);
    }

    private void Ouvrir(Utilisateur moi)
    {
        Services.Moi = moi;
        new MainWindow().Show();
        Close();
    }

    private async void Inscription_Click(object sender, RoutedEventArgs e)
    {
        var clubRecruteur = ClubRecruteur.SelectedItem as Club;
        var r = await Services.Auth.InscriptionAsync(new DemandeInscription(
            RoleChoisi, NomInscription.Text, EmailInscription.Text, MotDePasseInscription.Password,
            NomClub.Text, VilleClub.Text, Championnat.Text,
            clubRecruteur is { Id: > 0 } ? clubRecruteur.Id : null, Organisation.Text,
            DateNaissance.SelectedDate is { } date ? DateOnly.FromDateTime(date) : null, PosteInscription.SelectedItem as string));
        if (!r.Ok)
        {
            Message.Foreground = (System.Windows.Media.Brush)FindResource("BleuVif");
            Message.Text = r.Erreur;
            return;
        }

        Email.Text = r.Valeur!.Email;
        OngletConnexion.IsChecked = true;
        Message.Foreground = (System.Windows.Media.Brush)FindResource("Vert");
        Message.Text = r.Valeur.Valide ? "Compte créé ! Tu peux te connecter." : "Compte créé. Il sera actif dès que l'administrateur l'aura validé.";
    }
}
