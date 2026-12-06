using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TalentScout.Bureau.Fenetres;

namespace TalentScout.Bureau;

public partial class App : Application
{
    /// <summary>Journal des erreurs : %LOCALAPPDATA%\TalentScout\erreurs.log</summary>
    public static readonly string Journal = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TalentScout", "erreurs.log");

    public static void Noter(Exception ex)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Journal)!);
            File.AppendAllText(Journal, $"[{DateTime.Now:dd/MM/yyyy HH:mm:ss}] {ex}\n\n");
        }
        catch { /* le journal ne doit jamais faire planter l'appli */ }
    }

    public App()
    {
        // Enregistré dès la création de l'appli : une erreur avant l'ouverture de la 1re fenêtre
        // (ex. dans App.xaml ou le thème) est notée et affichée au lieu d'une fermeture silencieuse.
        AppDomain.CurrentDomain.UnhandledException += (_, ex) =>
        {
            if (ex.ExceptionObject is not Exception x) return;
            Noter(x);
            MessageBox.Show(x.ToString(), "éclosion - erreur au démarrage", MessageBoxButton.OK, MessageBoxImage.Error);
        };
        Noter(new Exception("Démarrage d'éclosion (information, pas une erreur)."));
    }

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        // Ajouté ici plutôt qu'en XAML : aucun type du projet n'est référencé dans le XAML,
        // ce qui évite la 2e passe de compilation XAML (source d'erreurs BG1002 avec certains SDK).
        Resources["Avatar"] = new Outils.AvatarConvertisseur();
        DispatcherUnhandledException += (_, ex) =>
        {
            Noter(ex.Exception);
            MessageBox.Show(ex.Exception.Message + $"\n\nDétails dans : {Journal}", "Erreur", MessageBoxButton.OK, MessageBoxImage.Error);
            ex.Handled = true;
            if (Current.Windows.Count == 0) Shutdown(); // aucune fenêtre ouverte : on quitte au lieu de rester invisible
        };

        // Petite fenêtre d'attente : la première connexion crée la base et peut prendre quelques secondes.
        var attente = new Window
        {
            Width = 420, Height = 150, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterScreen, Topmost = true,
            Background = (Brush)FindResource("Eclosion"),
            Content = new TextBlock
            {
                Text = "éclosion.\nConnexion à la base PostgreSQL…", Foreground = Brushes.White, FontSize = 18,
                FontWeight = FontWeights.SemiBold, TextAlignment = TextAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            },
        };
        attente.Show();
        // Connexion par défaut ; si elle échoue, on demande les réglages PostgreSQL (mot de passe de pgAdmin…)
        // et on les mémorise pour ce PC (%LOCALAPPDATA%\TalentScout\connexion.txt).
        string? chaine = null;
        while (true)
        {
            try
            {
                await Services.InitialiserAsync(chaine);
                if (chaine is not null) Core.Configuration.EnregistrerConnexion(chaine);
                break;
            }
            catch (Exception ex)
            {
                Noter(ex);
                attente.Hide();
                var reglage = new BaseWindow("Connexion impossible : " + ex.GetBaseException().Message);
                if (reglage.ShowDialog() != true) { Shutdown(); return; }
                chaine = reglage.Chaine;
                attente.Show();
            }
        }
        try
        {
            AfficherConnexion();
        }
        catch (Exception ex)
        {
            Noter(ex);
            MessageBox.Show(ex.Message + $"\n\nDétails dans : {Journal}", "éclosion", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown();
        }
        finally
        {
            attente.Close();
        }
    }

    /// <summary>Ouvre l'écran de connexion ; à la connexion, ouvre la fenêtre principale.</summary>
    public static void AfficherConnexion()
    {
        var connexion = new ConnexionWindow();
        connexion.Show();
        connexion.Activate();
    }
}
