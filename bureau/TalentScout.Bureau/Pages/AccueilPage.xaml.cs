using System.Windows.Controls;
using TalentScout.Bureau.Core.Models;
using TalentScout.Bureau.Outils;

namespace TalentScout.Bureau.Pages;

public partial class AccueilPage : UserControl
{
    public AccueilPage()
    {
        InitializeComponent();
        var moi = Services.Moi!;
        Bonjour.Text = $"Bonjour {moi.Nom.Split(' ')[0]} !";
        Accroche.Text = moi.Role switch
        {
            Role.Joueur => "Suis tes statistiques, tes tests physiques, ton classement et les propositions des recruteurs.",
            Role.Club => "Gère tes joueurs, tes matchs contre les autres clubs et les tests physiques de ton effectif.",
            Role.Recruteur => "Recherche les joueurs visibles de tous les clubs et envoie tes propositions.",
            _ => "Valide les nouveaux clubs et recruteurs, et garde la plateforme saine.",
        };
        Loaded += async (_, _) =>
        {
            var c = await Services.Admin.ChiffresAsync();
            Tuiles.Children.Clear();
            Tuiles.Children.Add(Ui.Tuile("Clubs", c.Clubs.ToString(), "Bleu"));
            Tuiles.Children.Add(Ui.Tuile("Joueurs", c.Joueurs.ToString(), "Rouge"));
            Tuiles.Children.Add(Ui.Tuile("Matchs joués", c.Matchs.ToString(), "Bleu"));
            Tuiles.Children.Add(Ui.Tuile("Recruteurs", c.Recruteurs.ToString(), "Rouge"));
            if (moi.Role == Role.Admin)
            {
                Tuiles.Children.Add(Ui.Tuile("Comptes à valider", c.EnAttente.ToString(), "Rouge"));
                Tuiles.Children.Add(Ui.Tuile("Comptes désactivés", c.Desactives.ToString(), "Bleu"));
            }
        };
    }
}
