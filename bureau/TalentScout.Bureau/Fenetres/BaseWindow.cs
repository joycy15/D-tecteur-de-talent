using System.Windows;
using System.Windows.Controls;
using Npgsql;

namespace TalentScout.Bureau.Fenetres;

/// <summary>
/// Réglage de la connexion à PostgreSQL quand la connexion par défaut échoue
/// (ex. PostgreSQL installé avec pgAdmin, utilisateur « postgres »). La base « eclosion » est créée automatiquement.
/// </summary>
public sealed class BaseWindow : Window
{
    private readonly TextBox _hote = new() { Text = "localhost" }, _port = new() { Text = "5432" },
        _utilisateur = new() { Text = "postgres" }, _base = new() { Text = "eclosion" };
    private readonly PasswordBox _motDePasse = new();
    public string? Chaine { get; private set; }

    public BaseWindow(string erreur)
    {
        Title = "éclosion - connexion à PostgreSQL";
        Width = 460; SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = (System.Windows.Media.Brush)FindResource("Page");
        Foreground = (System.Windows.Media.Brush)FindResource("Texte");
        FontFamily = new System.Windows.Media.FontFamily("Segoe UI"); FontSize = 14;

        var pile = new StackPanel();
        pile.Children.Add(new TextBlock { Text = "Connexion à la base", Style = (Style)FindResource("SousTitre") });
        pile.Children.Add(new TextBlock
        {
            Text = "Indique ton serveur PostgreSQL (celui de pgAdmin). Le mot de passe est celui choisi à l'installation de PostgreSQL. " +
                   "La base et les données de démonstration seront créées automatiquement.",
            Style = (Style)FindResource("Discret"), Margin = new Thickness(0, 0, 0, 12),
        });
        void Champ(string libelle, Control c) { pile.Children.Add(new Label { Content = libelle }); pile.Children.Add(c); }
        Champ("Serveur", _hote); Champ("Port", _port); Champ("Utilisateur", _utilisateur); Champ("Mot de passe", _motDePasse); Champ("Nom de la base", _base);
        var message = new TextBlock { Text = erreur, Foreground = (System.Windows.Media.Brush)FindResource("Rouge"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10), FontSize = 12 };
        pile.Children.Add(message);
        var ok = new Button { Content = "Se connecter", IsDefault = true, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0) };
        ok.Click += (_, _) =>
        {
            Chaine = new NpgsqlConnectionStringBuilder
            {
                Host = _hote.Text.Trim(), Port = int.TryParse(_port.Text, out var p) ? p : 5432,
                Username = _utilisateur.Text.Trim(), Password = _motDePasse.Password, Database = _base.Text.Trim(),
            }.ConnectionString;
            DialogResult = true;
        };
        pile.Children.Add(ok);
        Content = new Border { Style = (Style)FindResource("Carte"), Margin = new Thickness(18), Child = pile };
        Loaded += (_, _) => _motDePasse.Focus();
    }
}
