using System.Windows;
using TalentScout.Bureau.Core.Models;
using TalentScout.Bureau.Core.Services;
using TalentScout.Bureau.Outils;

namespace TalentScout.Bureau.Fenetres;

public partial class PropositionWindow : Window
{
    private readonly Joueur _joueur;
    private List<string> _emails = [];

    public PropositionWindow(Joueur joueur)
    {
        InitializeComponent();
        _joueur = joueur;
        Titre.Text = $"Proposition à {joueur.NomComplet} ({joueur.Club?.Nom ?? "sans club"})";
        TypeProp.ItemsSource = new Dictionary<TypeProposition, string>
        {
            [TypeProposition.Essai] = "Invitation à un essai", [TypeProposition.Pret] = "Prêt",
            [TypeProposition.Transfert] = "Transfert / signature", [TypeProposition.Contact] = "Prise de contact",
        };
        TypeProp.DisplayMemberPath = "Value";
        TypeProp.SelectedIndex = 0;
        Loaded += async (_, _) =>
        {
            _emails = await Services.Propositions.EmailsPourJoueurAsync(joueur.Id);
            Destinataires.Text = _emails.Count == 0 ? "Aucune adresse e-mail connue : la proposition arrivera seulement dans l'application."
                                                    : "Destinataires : " + string.Join(", ", _emails) + " (le joueur et son club). Ta messagerie s'ouvrira avec le message prêt.";
            if (_emails.Count == 0) { ParEmail.IsChecked = false; ParEmail.IsEnabled = false; }
        };
    }

    private TypeProposition Type => ((KeyValuePair<TypeProposition, string>)TypeProp.SelectedItem).Key;

    private async void Envoyer_Click(object sender, RoutedEventArgs e)
    {
        var erreur = await Services.Propositions.EnvoyerAsync(new Proposition { JoueurId = _joueur.Id, Type = Type, Message = Message.Text }, Services.Moi!);
        if (erreur is not null) { Erreur.Text = erreur; return; }
        if (ParEmail.IsChecked == true)
        {
            var moi = Services.Moi!;
            var type = ((KeyValuePair<TypeProposition, string>)TypeProp.SelectedItem).Value;
            Ui.Courriel(_emails, $"{type} — proposition pour {_joueur.NomComplet} (éclosion)",
                $"Bonjour,\n\n{Message.Text.Trim()}\n\n{PropositionService.NomExpediteur(moi)}\n{moi.Email}\n\n" +
                "Cette proposition est aussi visible dans l'application éclosion (menu « Propositions »).");
        }
        DialogResult = true;
    }
}
