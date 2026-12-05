using System.Windows;

namespace FootTalent;

public class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // Pas de App.xaml : on crée l'application WPF directement ici.
        var wpf = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        wpf.Run(new MainWindow(args));
    }
}
