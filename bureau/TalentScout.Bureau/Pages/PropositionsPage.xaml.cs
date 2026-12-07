using System.Windows;
using System.Windows.Controls;
using TalentScout.Bureau.Core.Models;
using TalentScout.Bureau.Core.Services;
using TalentScout.Bureau.Outils;

namespace TalentScout.Bureau.Pages;

/// <summary>
/// Joueur : propositions reçues (accepter, refuser, signaler).
/// Club : propositions envoyées et reçues par ses joueurs. Recruteur : envoyées. Admin : propositions signalées.
/// </summary>
public partial class PropositionsPage : UserControl
{
    private readonly Utilisateur _moi = Services.Moi!;

    public PropositionsPage()
    {
        InitializeComponent();
        if (_moi.Role == Role.Club)
        {
            Vue.ItemsSource = new[] { "Propositions envoyées par le club", "Propositions reçues par mes joueurs" };
            Vue.SelectedIndex = 0;
            Vue.Visibility = Visibility.Visible;
            Vue.Margin = new Thickness(0, 0, 0, 10);
        }
        ColonneJoueur.Visibility = _moi.Role == Role.Joueur ? Visibility.Collapsed : Visibility.Visible;
        Loaded += async (_, _) => await ChargerAsync();
    }

    private async Task ChargerAsync()
    {
        Grille.ItemsSource = _moi.Role switch
        {
            Role.Joueur => await Services.Propositions.RecuesParJoueurAsync(_moi.JoueurId ?? 0),
            Role.Admin => await Services.Propositions.SignaleesAsync(),
            Role.Club when Vue.SelectedIndex == 1 => await Services.Propositions.RecuesParLeClubAsync(_moi.ClubId ?? 0),
            _ => await Services.Propositions.EnvoyeesAsync(_moi.Id),
        };
        Detail.Visibility = Visibility.Collapsed;
    }

    private async void Vue_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded) await ChargerAsync();
    }

    private LigneProposition? Selection => Grille.SelectedItem as LigneProposition;

    private void Grille_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (Selection is not { } p) { Detail.Visibility = Visibility.Collapsed; return; }
        Detail.Visibility = Visibility.Visible;
        DetailTitre.Text = $"{p.TypeTexte} pour {p.Joueur}";
        DetailDe.Text = $"De {p.Expediteur}, le {p.EnvoyeeLe:dd/MM/yyyy à HH:mm}";
        DetailMessage.Text = p.Message;
        DetailReponse.Text = p.Statut == StatutProposition.EnAttente ? "En attente de réponse."
            : $"{p.StatutTexte}" + (p.Reponse is null ? "" : $" — « {p.Reponse} »");
        ZoneReponse.Visibility = _moi.Role == Role.Joueur && p.Statut == StatutProposition.EnAttente ? Visibility.Visible : Visibility.Collapsed;
        ZoneModeration.Visibility = _moi.Role == Role.Admin ? Visibility.Visible : Visibility.Collapsed;
        BoutonFiche.Visibility = _moi.Role == Role.Joueur ? Visibility.Collapsed : Visibility.Visible;
        BoutonEmail.Visibility = _moi.Role == Role.Admin ? Visibility.Collapsed : Visibility.Visible;
        BoutonEmail.Content = _moi.Role == Role.Joueur ? "✉ Répondre par e-mail" : "✉ Écrire au joueur par e-mail";
    }

    /// <summary>Le joueur répond à l'expéditeur ; l'expéditeur écrit au joueur et à son club.</summary>
    private async void Email_Click(object sender, RoutedEventArgs e)
    {
        if (Selection is not { } p) return;
        var a = _moi.Role == Role.Joueur
            ? (await Services.Propositions.EmailExpediteurAsync(p.Id) is { } x ? new List<string> { x } : [])
            : await Services.Propositions.EmailsPourJoueurAsync(p.JoueurId);
        Ui.Courriel(a, $"Re : {p.TypeTexte} — {p.Joueur} (éclosion)",
            $"Bonjour,\n\n\n\n{_moi.Nom}\n{_moi.Email}\n\n— Message d'origine ({p.EnvoyeeLe:dd/MM/yyyy}) :\n{p.Message}");
    }

    private async Task Repondre(bool accepte)
    {
        if (Selection is not { } p) return;
        if (await Services.Propositions.RepondreAsync(p.Id, accepte, Reponse.Text, _moi) is { } erreur) { Ui.Erreur(erreur); return; }
        Reponse.Clear();
        await ChargerAsync();
    }

    private async void Accepter_Click(object sender, RoutedEventArgs e) => await Repondre(true);
    private async void Refuser_Click(object sender, RoutedEventArgs e) => await Repondre(false);

    private async void Signaler_Click(object sender, RoutedEventArgs e)
    {
        if (Selection is not { } p || !Ui.Confirmer("Signaler cette proposition à l'administrateur (message abusif, arnaque…) ?")) return;
        if (await Services.Propositions.SignalerAsync(p.Id, _moi) is { } erreur) Ui.Erreur(erreur);
        else Ui.Info("Merci, l'administrateur va vérifier cette proposition.");
    }

    private async void Supprimer_Click(object sender, RoutedEventArgs e) => await Moderer(true);
    private async void Garder_Click(object sender, RoutedEventArgs e) => await Moderer(false);

    private async Task Moderer(bool supprimer)
    {
        if (Selection is not { } p) return;
        if (await Services.Propositions.ModererAsync(p.Id, supprimer, _moi) is { } erreur) Ui.Erreur(erreur);
        await ChargerAsync();
    }

    private async void AnalyseIa_Click(object sender, RoutedEventArgs e)
    {
        if (Selection is not { } p) return;
        Ui.AfficherIa("Aide à la modération", await Ui.AvecAttente(() => Services.Ia.AnalyseModerationAsync(p.Message, p.Expediteur)));
    }

    private void Fiche_Click(object sender, RoutedEventArgs e)
    {
        if (Selection is { } p) FicheJoueurPage.Ouvrir(p.JoueurId);
    }
}
