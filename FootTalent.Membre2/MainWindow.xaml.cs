using System.Diagnostics;
using System.Windows;
using Microsoft.AspNetCore.Builder;

namespace FootTalent;

public partial class MainWindow : Window
{
    private readonly string[] _args;
    private WebApplication? _web;
    private string _url = "";

    public MainWindow(string[] args)
    {
        _args = args;
        InitializeComponent();
        Loaded += OnLoaded;
        Closed += OnClosed;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        // 1) Démarrer le serveur Blazor en arrière-plan
        try
        {
            _web = await Task.Run(() => WebHostLauncher.StartAsync(_args));
            _url = _web.Urls.First();
        }
        catch (Exception ex)
        {
            LoadingText.Text = "Impossible de démarrer le serveur :\n" + ex.Message;
            StatusText.Text = "Erreur";
            return;
        }

        // 2) Afficher le site dans la fenêtre (WebView2 = moteur Edge)
        try
        {
            await Web.EnsureCoreWebView2Async();
            Web.NavigationCompleted += (_, _) => StatusText.Text = Web.Source?.ToString() ?? _url;
            Web.Source = new Uri(_url);
            Web.Visibility = Visibility.Visible;
            LoadingText.Visibility = Visibility.Collapsed;
            StatusText.Text = _url;
        }
        catch (Exception ex)
        {
            // WebView2 absent → on ouvre le site dans le navigateur par défaut
            LoadingText.Text = "WebView2 indisponible (" + ex.Message + ").\nLe site s'ouvre dans ton navigateur : " + _url;
            OpenInBrowser(_url);
        }
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        if (_web == null) return;
        try { Task.Run(() => _web.StopAsync()).Wait(TimeSpan.FromSeconds(3)); } catch { /* on quitte de toute façon */ }
    }

    private void Home_Click(object sender, RoutedEventArgs e)
    {
        if (Web.CoreWebView2 != null && _url != "") Web.CoreWebView2.Navigate(_url);
    }

    private void Refresh_Click(object sender, RoutedEventArgs e)
    {
        if (Web.CoreWebView2 != null) Web.Reload();
    }

    private void Browser_Click(object sender, RoutedEventArgs e)
    {
        var target = Web.Source?.ToString() ?? _url;
        if (target != "") OpenInBrowser(target);
    }

    private static void OpenInBrowser(string url) =>
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
}
