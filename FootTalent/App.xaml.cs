using System.Windows;
using System.Windows.Threading;
using FootTalent.Infrastructure;

namespace FootTalent;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Une erreur imprévue dans un clic de bouton affiche un message au lieu de fermer l'application.
        DispatcherUnhandledException += OnUnhandledException;

        try
        {
            AppServices.Initialize();   // crée les tables PostgreSQL + données de test
        }
        catch (Exception ex)
        {
            MessageBox.Show("Impossible d'ouvrir la base de données :\n\n" + ex.Message,
                "FootTalent", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown();
            return;
        }

        new MainWindow().Show();
    }

    private static void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        MessageBox.Show("Une erreur est survenue :\n\n" + e.Exception.Message,
            "FootTalent", MessageBoxButton.OK, MessageBoxImage.Warning);
        e.Handled = true;
    }
}
