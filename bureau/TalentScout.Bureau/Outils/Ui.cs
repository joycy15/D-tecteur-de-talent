using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace TalentScout.Bureau.Outils;

/// <summary>Petits éléments d'interface réutilisés (tuiles de chiffres, photos, messages).</summary>
public static class Ui
{
    public static Brush Pinceau(string cle) => (Brush)Application.Current.FindResource(cle);

    /// <summary>Tuile « chiffre clé » avec une barre de couleur.</summary>
    public static Border Tuile(string libelle, string valeur, string couleur = "Bleu", string? detail = null)
    {
        var pile = new StackPanel();
        pile.Children.Add(new Border { Height = 4, Width = 36, CornerRadius = new CornerRadius(2), Background = Pinceau(couleur), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 12) });
        pile.Children.Add(new TextBlock { Text = libelle, Style = (Style)Application.Current.FindResource("Discret") });
        pile.Children.Add(new TextBlock { Text = valeur, Style = (Style)Application.Current.FindResource("Chiffre"), Margin = new Thickness(0, 4, 0, 0) });
        if (detail is not null)
            pile.Children.Add(new TextBlock { Text = detail, Style = (Style)Application.Current.FindResource("Discret"), FontSize = 12 });
        return new Border { Style = (Style)Application.Current.FindResource("Carte"), Width = 210, Child = pile };
    }

    public static void Info(string message) => MessageBox.Show(message, "TalentScout", MessageBoxButton.OK, MessageBoxImage.Information);
    public static void Erreur(string message) => MessageBox.Show(message, "TalentScout", MessageBoxButton.OK, MessageBoxImage.Warning);
    public static bool Confirmer(string question) =>
        MessageBox.Show(question, "TalentScout", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

    /// <summary>Image WPF à partir des octets stockés en base (null si pas de photo).</summary>
    public static ImageSource? Image(byte[]? octets)
    {
        if (octets is null || octets.Length == 0) return null;
        var image = new BitmapImage();
        using var flux = new MemoryStream(octets);
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.DecodePixelWidth = 240;
        image.StreamSource = flux;
        image.EndInit();
        image.Freeze();
        return image;
    }

    /// <summary>Avatar rond : la photo si elle existe, sinon les initiales sur le dégradé éclosion.</summary>
    public static FrameworkElement Avatar(byte[]? photo, string nom, double taille = 44)
    {
        var source = Image(photo);
        if (source is not null)
            return new Ellipse(taille, new ImageBrush(source) { Stretch = Stretch.UniformToFill });
        var initiales = string.Concat(nom.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(m => char.ToUpper(m[0])));
        return new Grid
        {
            Width = taille, Height = taille,
            Children =
            {
                new Ellipse(taille, Pinceau("Eclosion")),
                new TextBlock { Text = initiales, Foreground = Brushes.White, FontWeight = FontWeights.Bold, FontSize = taille / 2.8, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
            },
        };
    }

    private sealed class Ellipse : Border
    {
        public Ellipse(double taille, Brush fond)
        {
            Width = taille; Height = taille; CornerRadius = new CornerRadius(taille / 2); Background = fond;
        }
    }
}
