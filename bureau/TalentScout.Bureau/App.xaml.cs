using System.Windows;
using TalentScout.Bureau.Fenetres;

namespace TalentScout.Bureau;

public partial class App : Application
{
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += (_, ex) =>
        {
            MessageBox.Show(ex.Exception.Message, "Erreur", MessageBoxButton.OK, MessageBoxImage.Error);
            ex.Handled = true;
        };
        try
        {
            await Services.InitialiserAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "Impossible de joindre la base PostgreSQL centrale.\n\n" +
                "Vérifie que PostgreSQL est démarré et la chaîne « ConnectionStrings:Central » dans appsettings.json.\n\n" +
                ex.Message, "TalentScout", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown();
            return;
        }
        AfficherConnexion();
    }

    /// <summary>Ouvre l'écran de connexion ; à la connexion, ouvre la fenêtre principale.</summary>
    public static void AfficherConnexion()
    {
        var connexion = new ConnexionWindow();
        connexion.Show();
    }
}
