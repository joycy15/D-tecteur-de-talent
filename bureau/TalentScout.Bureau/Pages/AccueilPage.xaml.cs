using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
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
            await BlocsAsync(moi);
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

    /// <summary>Derniers matchs et meilleurs scores, cliquables, sur l'accueil de chaque rôle.</summary>
    private async Task BlocsAsync(Utilisateur moi)
    {
        Bloc.Children.Clear();
        var grille = new Grid();
        grille.ColumnDefinitions.Add(new ColumnDefinition());
        grille.ColumnDefinitions.Add(new ColumnDefinition());

        var matchs = (await Services.Matchs.ListeAsync(new FiltreMatchs(ClubId: moi.Role is Role.Club or Role.Joueur ? moi.ClubId : null))).Take(5);
        var carteMatchs = Carte("Derniers matchs", matchs.Select(m => Ligne(
            $"{m.ClubDomicile!.Nom}  {m.Score}  {m.ClubExterieur!.Nom}", $"{m.Date:dd/MM/yyyy} · {m.Competition}", () => MatchDetailPage.Ouvrir(m.Id))));
        var top = (await Services.Classement.ClassementAsync(moi, new FiltreClassement(SeulementVisibles: moi.Role == Role.Recruteur))).Take(5);
        var carteTop = Carte("Meilleurs scores talent", top.Select(l => Ligne(
            $"{l.Rang}. {l.Nom}  —  {l.TalentTexte}", $"{l.Poste} · {l.Age} ans · {l.Club} · {l.TendanceTexte}", () => FicheJoueurPage.Ouvrir(l.JoueurId))));
        Grid.SetColumn(carteTop, 1);
        grille.Children.Add(carteMatchs);
        grille.Children.Add(carteTop);
        Bloc.Children.Add(grille);

        if (moi.Role == Role.Admin)
        {
            var reset = new Button { Content = "Réinitialiser les données de démonstration", Style = (Style)FindResource("BoutonRouge"), HorizontalAlignment = HorizontalAlignment.Left };
            reset.Click += async (_, _) =>
            {
                if (!Ui.Confirmer("Effacer TOUTES les données et recréer les données de démonstration ?")) return;
                await using (var ctx = Services.Db()) await TalentScout.Bureau.Core.Data.DonneesDemo.ReinitialiserAsync(ctx);
                Ui.Info("Données de démonstration recréées. Reconnecte-toi.");
                Services.Moi = null;
                App.AfficherConnexion();
                MainWindow.Courante?.Close();
            };
            Bloc.Children.Add(reset);
        }
    }

    private Border Carte(string titre, IEnumerable<UIElement> lignes)
    {
        var pile = new StackPanel();
        pile.Children.Add(new TextBlock { Text = titre, Style = (Style)FindResource("SousTitre") });
        var vide = true;
        foreach (var l in lignes) { pile.Children.Add(l); vide = false; }
        if (vide) pile.Children.Add(new TextBlock { Text = "Rien pour l'instant.", Style = (Style)FindResource("Discret") });
        return new Border { Style = (Style)FindResource("Carte"), Child = pile };
    }

    private static Border Ligne(string titre, string detail, Action ouvrir)
    {
        var pile = new StackPanel();
        pile.Children.Add(new TextBlock { Text = titre, FontWeight = FontWeights.SemiBold });
        pile.Children.Add(new TextBlock { Text = detail, Foreground = Ui.Pinceau("GrisDiscret"), FontSize = 12 });
        var ligne = new Border { Child = pile, Padding = new Thickness(10, 8, 10, 8), CornerRadius = new CornerRadius(10), Cursor = Cursors.Hand, Background = System.Windows.Media.Brushes.Transparent };
        ligne.MouseEnter += (_, _) => ligne.Background = Ui.Pinceau("Survol");
        ligne.MouseLeave += (_, _) => ligne.Background = System.Windows.Media.Brushes.Transparent;
        ligne.MouseLeftButtonUp += (_, _) => ouvrir();
        return ligne;
    }
}
