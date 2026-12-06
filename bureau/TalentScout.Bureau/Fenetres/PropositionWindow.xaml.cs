using System.Windows;
using TalentScout.Bureau.Core.Models;

namespace TalentScout.Bureau.Fenetres;

public partial class PropositionWindow : Window
{
    private readonly Joueur _joueur;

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
    }

    private TypeProposition Type => ((KeyValuePair<TypeProposition, string>)TypeProp.SelectedItem).Key;

    private async void Envoyer_Click(object sender, RoutedEventArgs e)
    {
        var erreur = await Services.Propositions.EnvoyerAsync(new Proposition { JoueurId = _joueur.Id, Type = Type, Message = Message.Text }, Services.Moi!);
        if (erreur is not null) { Erreur.Text = erreur; return; }
        DialogResult = true;
    }
}
