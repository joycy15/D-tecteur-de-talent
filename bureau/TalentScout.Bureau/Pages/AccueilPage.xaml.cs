using System.Windows.Controls;
using TalentScout.Bureau.Core.Models;
using TalentScout.Bureau.Core.Services;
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
            if (moi.Role == Role.Joueur && moi.JoueurId is { } id && await Services.Joueurs.ChargerAsync(id) is { } j)
            {
                var score = Classements.Calculer(j);
                var pos = await Services.Classement.PositionAsync(id);
                Tuiles.Children.Add(Ui.Tuile("Mon score talent", score.Talent?.ToString("0.0") ?? "—", "Rouge", "sur 100"));
                Tuiles.Children.Add(Ui.Tuile("Rang dans mon club", pos.RangClub is { } rc ? $"{rc} / {pos.TailleClub}" : "—", "Bleu"));
                Tuiles.Children.Add(Ui.Tuile("Rang dans la base", pos.RangBase is { } rb ? $"{rb} / {pos.TailleBase}" : "—", "Rouge"));
                var attente = await Services.Propositions.EnAttenteAsync(id);
                Tuiles.Children.Add(Ui.Tuile("Propositions en attente", attente.ToString(), "Rouge", attente > 0 ? "à lire dans « Propositions »" : null));
                Tuiles.Children.Add(Ui.Tuile("Parmi mes pairs", pos.RangPairs is { } rp ? $"{rp} / {pos.TaillePairs}" : "—", "Bleu", pos.LibellePairs));
                return;
            }
            if (moi.Role == Role.Club)
            {
                var top = (await Services.Classement.ClassementAsync(moi, new FiltreClassement(moi.ClubId))).Take(3).ToList();
                foreach (var (l, i) in top.Select((l, i) => (l, i)))
                    Tuiles.Children.Add(Ui.Tuile($"Top {i + 1} du club", l.TalentTexte, i % 2 == 0 ? "Rouge" : "Bleu", l.Nom));
            }
            Tuiles.Children.Add(Ui.Tuile("Clubs", c.Clubs.ToString(), "Bleu"));
            Tuiles.Children.Add(Ui.Tuile("Joueurs", c.Joueurs.ToString(), "Rouge"));
            Tuiles.Children.Add(Ui.Tuile("Matchs joués", c.Matchs.ToString(), "Bleu"));
            Tuiles.Children.Add(Ui.Tuile("Recruteurs", c.Recruteurs.ToString(), "Rouge"));
            if (moi.Role == Role.Admin)
            {
                Tuiles.Children.Add(Ui.Tuile("Comptes à valider", c.EnAttente.ToString(), "Rouge"));
                Tuiles.Children.Add(Ui.Tuile("Comptes désactivés", c.Desactives.ToString(), "Bleu"));
                Tuiles.Children.Add(Ui.Tuile("Propositions envoyées", c.Propositions.ToString(), "Bleu"));
                Tuiles.Children.Add(Ui.Tuile("Signalements à traiter", c.Signalements.ToString(), "Rouge"));
            }
        };
    }
}
