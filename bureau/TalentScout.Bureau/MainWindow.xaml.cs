using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TalentScout.Bureau.Core.Models;

namespace TalentScout.Bureau;

public partial class MainWindow : Window
{
    public static MainWindow? Courante { get; private set; }

    public MainWindow()
    {
        InitializeComponent();
        Outils.Ecran.Ajuster(this, agrandirSiPetit: true);
        Courante = this;
        var moi = Services.Moi!;
        NomUtilisateur.Text = moi.Nom;
        DetailUtilisateur.Text = moi.Email;
        Espace.Text = moi.Role switch
        {
            Role.Joueur => "ESPACE JOUEUR",
            Role.Club => "ESPACE CLUB · " + (moi.Club?.Nom ?? "").ToUpperInvariant(),
            Role.Recruteur => "ESPACE RECRUTEUR",
            _ => "ADMINISTRATION",
        };
        string? section = null;
        foreach (var entree in Navigation.MenuPour(moi.Role))
        {
            if (entree.Section != section)
            {
                section = entree.Section;
                Menu.Children.Add(new TextBlock { Text = section, Style = (Style)FindResource("SectionMenu") });
            }
            var bouton = new RadioButton { Style = (Style)FindResource("Nav"), GroupName = "menu", Tag = entree };
            var ligne = new StackPanel { Orientation = Orientation.Horizontal };
            ligne.Children.Add(new TextBlock { Text = entree.Glyphe, FontFamily = new FontFamily("Segoe MDL2 Assets"), Width = 28, VerticalAlignment = VerticalAlignment.Center });
            ligne.Children.Add(new TextBlock { Text = entree.Libelle });
            bouton.Content = ligne;
            bouton.Checked += (_, _) => { _historique.Clear(); Afficher(entree.Libelle, entree.SousTitre, entree.Creer(), empiler: false); };
            Menu.Children.Add(bouton);
        }
        if (Menu.Children.OfType<RadioButton>().FirstOrDefault() is { } premier) premier.IsChecked = true;
    }

    /// <summary>Ouvre une entrée du menu par son libellé (raccourcis de l'accueil).</summary>
    public void AllerA(string libelle)
    {
        if (Menu.Children.OfType<RadioButton>().FirstOrDefault(b => (b.Tag as EntreeMenu)?.Libelle == libelle) is { } b) b.IsChecked = true;
    }

    private readonly Stack<(string Titre, string SousTitre, object? Page)> _historique = new();

    /// <summary>Affiche une page ; une fiche ouverte depuis une liste garde la liste pour le bouton « Retour ».</summary>
    public void Afficher(string titre, string sousTitre, UserControl page, bool empiler = true)
    {
        if (empiler && Contenu.Content is not null) _historique.Push((TitrePage.Text, SousTitrePage.Text, Contenu.Content));
        TitrePage.Text = titre;
        SousTitrePage.Text = sousTitre;
        Contenu.Content = page;
        BoutonRetour.Visibility = _historique.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Retour_Click(object sender, RoutedEventArgs e) => Revenir();

    /// <summary>Revient à la page précédente ; renvoie faux s'il n'y en a pas.</summary>
    public bool Revenir()
    {
        if (_historique.Count == 0) return false;
        var (titre, sousTitre, page) = _historique.Pop();
        TitrePage.Text = titre; SousTitrePage.Text = sousTitre; Contenu.Content = page;
        BoutonRetour.Visibility = _historique.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        return true;
    }

    private void Deconnexion_Click(object sender, RoutedEventArgs e)
    {
        Services.Moi = null;
        App.AfficherConnexion();
        Close();
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        if (Services.Moi is not null) Application.Current.Shutdown();
    }
}
