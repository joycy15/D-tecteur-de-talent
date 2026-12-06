using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FootTalent.Infrastructure;
using FootTalent.Models;

namespace FootTalent.UI;

/// <summary>Petits outils d'interface : couleurs, avatars, puces, tuiles, images.</summary>
public static class UiKit
{
    // ---------- Couleurs ----------
    private static readonly Dictionary<string, SolidColorBrush> Cache = new();

    public static SolidColorBrush Hex(string hex)
    {
        if (Cache.TryGetValue(hex, out var brush)) return brush;
        brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        Cache[hex] = brush;
        return brush;
    }

    public static Brush Primary => Hex("#12805C");
    public static Brush Muted => Hex("#5F7068");
    public static Brush Line => Hex("#E0E7E3");

    public static Style Resource(string key) => (Style)Application.Current.FindResource(key);

    // ---------- Postes, tendances, statuts ----------
    public static (Brush Fore, Brush Back) PositionColors(string position) => position switch
    {
        "Gardien" => (Hex("#9A6700"), Hex("#FFF4D6")),
        "Défenseur" => (Hex("#1D4ED8"), Hex("#E3ECFF")),
        "Milieu" => (Hex("#0B6B4D"), Hex("#DFF4EA")),
        "Attaquant" => (Hex("#B42318"), Hex("#FDE8E6")),
        _ => (Hex("#475467"), Hex("#EEF1F4"))
    };

    public static string AvatarColor(string position) => position switch
    {
        "Gardien" => "#D99A00",
        "Défenseur" => "#2F6FED",
        "Milieu" => "#12805C",
        "Attaquant" => "#D6453D",
        _ => "#667085"
    };

    public static (Brush Fore, Brush Back) RoleColors(string role) => role switch
    {
        AppRoles.Joueur => (Hex("#1D4ED8"), Hex("#E3ECFF")),
        AppRoles.Recruteur => (Hex("#0B6B4D"), Hex("#DFF4EA")),
        AppRoles.Admin => (Hex("#9A6700"), Hex("#FFF4D6")),
        _ => (Hex("#475467"), Hex("#EEF1F4"))
    };

    public static string RoleAvatarColor(string role) => role switch
    {
        AppRoles.Joueur => "#2F6FED",
        AppRoles.Recruteur => "#12805C",
        AppRoles.Admin => "#D99A00",
        _ => "#667085"
    };

    public static (string Text, Brush Fore, Brush Back) TrendInfo(Trend trend) => trend switch
    {
        Trend.Up => ("▲ En hausse", Hex("#0B6B4D"), Hex("#DFF4EA")),
        Trend.Down => ("▼ En baisse", Hex("#B42318"), Hex("#FDE8E6")),
        _ => ("— Pas assez de matchs", Hex("#667085"), Hex("#EEF1F4"))
    };

    public static (Brush Fore, Brush Back) StatusColors(string status) => status switch
    {
        ContactStatus.Accepted => (Hex("#0B6B4D"), Hex("#DFF4EA")),
        ContactStatus.Refused => (Hex("#B42318"), Hex("#FDE8E6")),
        _ => (Hex("#9A6700"), Hex("#FFF4D6"))
    };

    /// <summary>Vert ≥ 70, ambre ≥ 60, rouge en dessous.</summary>
    public static Brush ScoreBrush(double? score)
    {
        if (score == null) return Hex("#98A2B3");
        if (score >= 70) return Hex("#12805C");
        if (score >= 60) return Hex("#E8A400");
        return Hex("#D6453D");
    }

    public static string Num(double? value) => value?.ToString("0.#") ?? "—";

    // ---------- Avatars ----------
    public static string Initials(string name)
    {
        var parts = (name ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0) return "?";
        if (parts.Length == 1) return parts[0].Substring(0, 1).ToUpperInvariant();
        return (parts[0].Substring(0, 1) + parts[^1].Substring(0, 1)).ToUpperInvariant();
    }

    /// <summary>Photo du joueur si elle existe, sinon pastille de couleur + initiales.</summary>
    public static (Brush Fill, string Initials) Avatar(string name, string? photoUrl, string position)
    {
        var image = LoadImage(photoUrl, 320);
        if (image != null)
        {
            var brush = new ImageBrush(image) { Stretch = Stretch.UniformToFill };
            brush.Freeze();
            return (brush, "");
        }
        return (Hex(AvatarColor(position)), Initials(name));
    }

    // ---------- Fichiers / images ----------
    /// <summary>Transforme un chemin enregistré en base (uploads/profils/x.jpg ou /uploads/...) en chemin disque.</summary>
    public static string? ResolveLocalPath(string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;
        string path;
        if (url.StartsWith('/') || url.StartsWith('\\'))
            path = System.IO.Path.Combine(AppPaths.DataDir, url.TrimStart('/', '\\'));
        else if (System.IO.Path.IsPathRooted(url))
            path = url;
        else
            path = System.IO.Path.Combine(AppPaths.DataDir, url);
        return File.Exists(path) ? path : null;
    }

    public static BitmapImage? LoadImage(string? url, int decodeWidth = 480)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;
        try
        {
            Uri uri;
            if (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                uri = new Uri(url);
            }
            else
            {
                var path = ResolveLocalPath(url);
                if (path == null) return null;
                uri = new Uri(path);
            }

            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;            // ne garde pas le fichier verrouillé
            bmp.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
            bmp.DecodePixelWidth = decodeWidth;
            bmp.UriSource = uri;
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch
        {
            return null;
        }
    }

    // ---------- Éléments construits en code ----------
    public static Border Chip(string text, Brush fore, Brush back, double fontSize = 11.5)
    {
        return new Border
        {
            Background = back,
            CornerRadius = new CornerRadius(999),
            Padding = new Thickness(10, 3, 10, 4),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock { Text = text, Foreground = fore, FontSize = fontSize, FontWeight = FontWeights.SemiBold }
        };
    }

    public static Border TrendChip(Trend trend)
    {
        var (text, fore, back) = TrendInfo(trend);
        return Chip(text, fore, back, 12.5);
    }

    public static System.Windows.Shapes.Path Icon(string key, double size, Brush fill)
    {
        return new System.Windows.Shapes.Path
        {
            Data = (Geometry)Application.Current.FindResource(key),
            Fill = fill,
            Width = size,
            Height = size,
            Stretch = Stretch.Uniform,
            VerticalAlignment = VerticalAlignment.Center
        };
    }

    /// <summary>Tuile de chiffre clé (Matchs, Buts…).</summary>
    public static Border KpiTile(string label, string value, string? hint = null)
    {
        var stack = new StackPanel();
        stack.Children.Add(new TextBlock { Text = label.ToUpperInvariant(), Style = Resource("Caption") });
        stack.Children.Add(new TextBlock
        {
            Text = value, FontSize = 28, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 6, 0, 0),
            Foreground = Hex("#10231A")
        });
        if (!string.IsNullOrEmpty(hint))
            stack.Children.Add(new TextBlock { Text = hint, Style = Resource("Muted"), FontSize = 12 });

        return new Border { Style = Resource("Card"), Padding = new Thickness(18, 16, 18, 16), Child = stack };
    }

    /// <summary>Barre de progression 0–100 (deux colonnes proportionnelles).</summary>
    public static Grid Bar(double value, Brush fill, double height = 10)
    {
        value = Math.Clamp(value, 0, 100);
        var grid = new Grid { Height = height };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(value, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100 - value, GridUnitType.Star) });

        var track = new Border { Background = Hex("#E7EDE9"), CornerRadius = new CornerRadius(height / 2) };
        Grid.SetColumnSpan(track, 2);
        grid.Children.Add(track);

        var bar = new Border { Background = fill, CornerRadius = new CornerRadius(height / 2) };
        Grid.SetColumn(bar, 0);
        grid.Children.Add(bar);
        return grid;
    }

    /// <summary>Liste à puces colorées (conseils).</summary>
    public static StackPanel BulletList(IEnumerable<string> items, Brush bullet, string emptyText)
    {
        var panel = new StackPanel();
        var any = false;
        foreach (var text in items)
        {
            any = true;
            var row = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var dot = new Border
            {
                Width = 8, Height = 8, CornerRadius = new CornerRadius(4), Background = bullet,
                Margin = new Thickness(0, 6, 12, 0), VerticalAlignment = VerticalAlignment.Top
            };
            var label = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, FontSize = 13.5, LineHeight = 20 };
            Grid.SetColumn(label, 1);
            row.Children.Add(dot);
            row.Children.Add(label);
            panel.Children.Add(row);
        }
        if (!any)
            panel.Children.Add(new TextBlock { Text = emptyText, Style = Resource("Muted") });
        return panel;
    }

    /// <summary>Carte « rien à afficher » (profil absent, liste vide…).</summary>
    public static Border EmptyState(string iconKey, string title, string text)
    {
        var circle = new Border
        {
            Width = 64, Height = 64, CornerRadius = new CornerRadius(32), Background = Hex("#E3F3EC"),
            HorizontalAlignment = HorizontalAlignment.Center,
            Child = Icon(iconKey, 28, Primary)
        };
        var stack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, MaxWidth = 420 };
        stack.Children.Add(circle);
        stack.Children.Add(new TextBlock
        {
            Text = title, Style = Resource("H2"), FontSize = 18, TextAlignment = TextAlignment.Center,
            Margin = new Thickness(0, 16, 0, 6), HorizontalAlignment = HorizontalAlignment.Center
        });
        stack.Children.Add(new TextBlock
        {
            Text = text, Style = Resource("Muted"), TextAlignment = TextAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center
        });

        return new Border
        {
            Style = Resource("Card"), Padding = new Thickness(40, 44, 40, 44),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(32, 40, 32, 0), Child = stack
        };
    }

    /// <summary>Affiche un message de retour (vert = succès, rouge = erreur) dans un TextBlock.</summary>
    public static void Say(TextBlock target, string message, bool ok)
    {
        target.Text = message;
        target.Foreground = ok ? Hex("#0B6B4D") : Hex("#C8362D");
        target.Visibility = Visibility.Visible;
    }

    /// <summary>Un DataGrid dans une page qui défile « mange » la molette : on la renvoie à la page.</summary>
    public static void ForwardWheel(UIElement element)
    {
        element.PreviewMouseWheel += (sender, e) =>
        {
            if (e.Handled) return;
            e.Handled = true;
            var args = new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta)
            {
                RoutedEvent = UIElement.MouseWheelEvent,
                Source = sender
            };
            ((sender as FrameworkElement)?.Parent as UIElement)?.RaiseEvent(args);
        };
    }

    /// <summary>Ouvre un lien ou un fichier avec le programme par défaut de Windows.</summary>
    public static void OpenExternal(string url)
    {
        try
        {
            var target = url;
            if (!url.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                target = ResolveLocalPath(url) ?? url;
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(target) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show("Impossible d'ouvrir ce lien :\n" + ex.Message, "FootTalent",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    public static string FrenchDate(DateTime date)
    {
        var text = date.ToString("dddd d MMMM yyyy", new CultureInfo("fr-FR"));
        return char.ToUpper(text[0]) + text.Substring(1);
    }
}
