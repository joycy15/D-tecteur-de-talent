using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using TalentScout.Bureau.Core;
using TalentScout.Bureau.Outils;

namespace TalentScout.Bureau.Pages;

/// <summary>Réglage de la clé Gemini (enregistrée sur ce PC) et test de connexion à l'IA.</summary>
public partial class ParametresPage : UserControl
{
    public ParametresPage()
    {
        InitializeComponent();
        Cle.Text = Services.Config.GeminiCle;
        MajEtat();
    }

    private void MajEtat()
    {
        var active = Services.Ia.Active;
        Etat.Text = active ? $"● Clé enregistrée (modèle {Services.Config.GeminiModele}). Clique sur « Tester » pour vérifier qu'elle marche."
                           : "● Aucune clé : l'IA utilise les réponses de secours.";
        Etat.Foreground = Ui.Pinceau(active ? "Vert" : "Rouge");
    }

    private async Task TesterAsync()
    {
        Resultat.Text = "Test en cours…";
        Resultat.Foreground = Ui.Pinceau("GrisDiscret");
        var (ok, message) = await Ui.AvecAttente(() => Services.Ia.TesterAsync());
        Resultat.Text = (ok ? "✔ " : "✖ ") + message;
        Resultat.Foreground = Ui.Pinceau(ok ? "Vert" : "BleuVif");
    }

    private async void Enregistrer_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(Cle.Text)) { Resultat.Text = "Colle d'abord ta clé."; Resultat.Foreground = Ui.Pinceau("BleuVif"); return; }
            Configuration.EnregistrerCleGemini(Cle.Text);
            Services.RechargerIa();
            MajEtat();
            await TesterAsync();
        }
        catch (Exception ex) { Resultat.Text = "Impossible d'enregistrer la clé : " + ex.Message; }
    }

    private async void Tester_Click(object sender, RoutedEventArgs e) => await TesterAsync();

    private void Effacer_Click(object sender, RoutedEventArgs e)
    {
        Configuration.EnregistrerCleGemini(null);
        Services.RechargerIa();
        Cle.Text = Services.Config.GeminiCle; // une clé peut encore venir de GEMINI_API_KEY ou d'appsettings.json
        Resultat.Text = Services.Ia.Active ? "Clé effacée de ce PC, mais une autre clé est définie (variable GEMINI_API_KEY ou appsettings.json)." : "Clé effacée.";
        Resultat.Foreground = Ui.Pinceau("GrisDiscret");
        MajEtat();
    }

    private void Studio_Click(object sender, RoutedEventArgs e)
    {
        try { Process.Start(new ProcessStartInfo("https://aistudio.google.com/apikey") { UseShellExecute = true }); }
        catch (Exception ex) { Ui.Erreur("Impossible d'ouvrir le navigateur : " + ex.Message); }
    }
}
