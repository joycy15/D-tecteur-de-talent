using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TalentScout.Bureau.Core.Services;
using TalentScout.Bureau.Outils;

namespace TalentScout.Bureau.Pages;

/// <summary>Assistant IA football : conversation avec historique, réponses fondées sur les données de l'utilisateur connecté.</summary>
public partial class AssistantPage : UserControl
{
    /// <summary>Historique gardé tant que l'appli est ouverte (par utilisateur), même si on change de page.</summary>
    private static readonly Dictionary<int, List<MessageIa>> Historiques = new();
    private readonly List<MessageIa> _historique;
    private bool _occupe;

    public AssistantPage()
    {
        InitializeComponent();
        var moi = Services.Moi!;
        if (!Historiques.TryGetValue(moi.Id, out _historique!)) Historiques[moi.Id] = _historique = [];
        foreach (var s in AssistantService.Suggestions(moi.Role))
        {
            var b = new Button { Content = s, Style = (Style)FindResource("BoutonClair"), Margin = new Thickness(0, 0, 8, 6), FontSize = 12 };
            b.Click += async (_, _) => await EnvoyerAsync(s);
            Suggestions.Children.Add(b);
        }
        Statut.Text = Services.Ia.Active
            ? "✨ IA en ligne (Gemini) : parle-moi de tout ; pour le foot, je connais tes données."
            : "⚠ Aucune clé Gemini : réponses de secours par règles. Ajoute une clé dans « Paramètres » pour une vraie conversation.";
        Statut.Foreground = Ui.Pinceau(Services.Ia.Active ? "Vert" : "Rouge");
        if (_historique.Count == 0)
            Bulle(new MessageIa(false, $"Bonjour {moi.Nom} ! Je suis l'assistant football d'éclosion. Pose-moi une question ou choisis une suggestion en bas."), false);
        foreach (var m in _historique) Bulle(m, false);
        Loaded += (_, _) => { Question.Focus(); Defilement.ScrollToEnd(); };
    }

    private TextBlock Bulle(MessageIa m, bool defiler = true)
    {
        var texte = new TextBlock
        {
            Text = m.Texte, TextWrapping = TextWrapping.Wrap, LineHeight = 21,
            Foreground = Ui.Pinceau(m.DeLUtilisateur ? "TexteSurAccent" : "Texte"),
        };
        var bord = new Border
        {
            Child = texte, Padding = new Thickness(14, 10, 14, 10), CornerRadius = new CornerRadius(12), MaxWidth = 720, Margin = new Thickness(0, 0, 0, 10),
            Background = Ui.Pinceau(m.DeLUtilisateur ? "Bleu" : "FondChamp"),
            HorizontalAlignment = m.DeLUtilisateur ? HorizontalAlignment.Right : HorizontalAlignment.Left,
        };
        Fil.Children.Add(bord);
        if (defiler) Defilement.ScrollToEnd();
        return texte;
    }

    private async Task EnvoyerAsync(string question)
    {
        question = question.Trim();
        if (question.Length == 0 || _occupe) return;
        _occupe = true; BoutonEnvoyer.IsEnabled = false;
        var avant = _historique.ToList();
        var q = new MessageIa(true, question);
        _historique.Add(q); Bulle(q);
        Question.Clear();
        // Bulle de réponse affichée tout de suite, remplie au fur et à mesure (streaming).
        var bulle = Bulle(new MessageIa(false, "● ● ●"));
        var recu = false;
        var minuterie = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        var points = 0;
        minuterie.Tick += (_, _) => { if (!recu) bulle.Text = new[] { "●", "● ●", "● ● ●" }[points++ % 3]; };
        minuterie.Start();
        MessageIa r;
        try
        {
            var rep = await Services.Assistant.RepondreAsync(Services.Moi!, avant, question, bout => Dispatcher.Invoke(() =>
            {
                if (!recu) { recu = true; bulle.Text = ""; }
                bulle.Text += bout;
                Defilement.ScrollToEnd();
            }));
            r = new MessageIa(false, rep.Texte, rep.Repli);
        }
        catch (Exception ex) { r = new MessageIa(false, "Désolé, une erreur est survenue : " + ex.Message, true); }
        minuterie.Stop();
        bulle.Text = r.Texte;
        _historique.Add(r);
        Defilement.ScrollToEnd();
        _occupe = false; BoutonEnvoyer.IsEnabled = true; Question.Focus();
    }

    private async void Envoyer_Click(object sender, RoutedEventArgs e) => await EnvoyerAsync(Question.Text);

    private async void Question_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && (Keyboard.Modifiers & ModifierKeys.Shift) == 0)
        {
            e.Handled = true;
            await EnvoyerAsync(Question.Text);
        }
    }

    private void Nouvelle_Click(object sender, RoutedEventArgs e)
    {
        _historique.Clear();
        Fil.Children.Clear();
        Bulle(new MessageIa(false, "Nouvelle conversation. Que veux-tu savoir ?"));
    }
}
