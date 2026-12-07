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

    /// <summary>Fenêtre de réponse de l'IA (avec la mention « réponse de secours » si l'IA n'est pas configurée).</summary>
    public static void AfficherIa(string titre, TalentScout.Bureau.Core.Services.ReponseIa r)
    {
        var pile = new StackPanel { Margin = new Thickness(22) };
        pile.Children.Add(new TextBlock { Text = "✨ " + titre, Style = (Style)Application.Current.FindResource("SousTitre") });
        pile.Children.Add(new TextBlock { Text = r.Texte, TextWrapping = TextWrapping.Wrap, LineHeight = 22 });
        pile.Children.Add(new TextBlock
        {
            Text = r.Repli ? Services.Ia.NoteRepli
                           : "Réponse générée par l'IA (Gemini). Elle aide à décider : vérifie toujours avec les données.",
            Style = (Style)Application.Current.FindResource("Discret"), FontSize = 12, Margin = new Thickness(0, 16, 0, 0),
        });
        new Window
        {
            Title = "Assistant IA", Width = 560, SizeToContent = SizeToContent.Height, MaxHeight = 700,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = MainWindow.Courante,
            Background = Pinceau("Page"), Foreground = Pinceau("Texte"), FontFamily = new FontFamily("Segoe UI"), FontSize = 14,
            Content = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = new Border { Style = (Style)Application.Current.FindResource("Carte"), Margin = new Thickness(16), Child = pile } },
        }.ShowDialog();
    }

    /// <summary>Lance une demande à l'IA avec le curseur d'attente.</summary>
    public static async Task<T> AvecAttente<T>(Func<Task<T>> action)
    {
        System.Windows.Input.Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;
        try { return await action(); }
        finally { System.Windows.Input.Mouse.OverrideCursor = null; }
    }

    /// <summary>Un lien s'ouvre dans le navigateur ; un fichier est copié dans le dossier temporaire puis lu par le lecteur vidéo de Windows.</summary>
    public static async Task OuvrirVideoAsync(TalentScout.Bureau.Core.Services.InfoVideo v)
    {
        try
        {
            var cible = v.Url;
            if (cible is null)
            {
                var (nom, contenu) = v.DuJoueur ? await Services.Matchs.ContenuVideoJoueurAsync(v.Id) : await Services.Matchs.ContenuVideoAsync(v.Id);
                if (contenu is null) { Erreur("Le fichier de cette vidéo est introuvable."); return; }
                cible = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"eclosion-video-{(v.DuJoueur ? "j" : "m")}{v.Id}-{nom}");
                if (!System.IO.File.Exists(cible)) await System.IO.File.WriteAllBytesAsync(cible, contenu);
            }
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(cible) { UseShellExecute = true });
        }
        catch (Exception ex) { Erreur("Impossible d'ouvrir la vidéo : " + ex.Message); }
    }

    /// <summary>Ouvre Gmail dans le navigateur avec l'e-mail prérempli (adresses prises dans la base) ; sinon copie le texte.</summary>
    public static void Courriel(IReadOnlyList<string> destinataires, string sujet, string corps)
    {
        if (destinataires.Count == 0) { Erreur("Aucune adresse e-mail connue pour ce destinataire."); return; }
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                TalentScout.Bureau.Core.Services.PropositionService.Gmail(destinataires, sujet, corps)) { UseShellExecute = true });
        }
        catch (Exception)
        {
            Clipboard.SetText($"À : {string.Join(", ", destinataires)}\nObjet : {sujet}\n\n{corps}");
            Info("Impossible d'ouvrir le navigateur. L'e-mail (adresse, objet et texte) a été copié : colle-le dans Gmail.");
        }
    }

    public static void Info(string message) => MessageBox.Show(message, "éclosion", MessageBoxButton.OK, MessageBoxImage.Information);
    public static void Erreur(string message) => MessageBox.Show(message, "éclosion", MessageBoxButton.OK, MessageBoxImage.Warning);
    public static bool Confirmer(string question) =>
        MessageBox.Show(question, "éclosion", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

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
