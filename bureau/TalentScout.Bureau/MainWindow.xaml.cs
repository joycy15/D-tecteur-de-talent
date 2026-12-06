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
            bouton.Checked += (_, _) => Afficher(entree.Libelle, entree.SousTitre, entree.Creer());
            Menu.Children.Add(bouton);
        }
        if (Menu.Children.OfType<RadioButton>().FirstOrDefault() is { } premier) premier.IsChecked = true;
    }

    /// <summary>Affiche une page dans la zone de contenu (utilisé aussi pour ouvrir une fiche).</summary>
    public void Afficher(string titre, string sousTitre, UserControl page)
    {
        TitrePage.Text = titre;
        SousTitrePage.Text = sousTitre;
        Contenu.Content = page;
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
