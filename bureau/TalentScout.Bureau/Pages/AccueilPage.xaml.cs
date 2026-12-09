using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TalentScout.Bureau.Core.Models;
using TalentScout.Bureau.Core.Services;
using TalentScout.Bureau.Outils;

namespace TalentScout.Bureau.Pages;

/// <summary>
/// Tableau de bord : bandeau + raccourcis, 4 chiffres clés, puis deux colonnes
/// (à gauche « à traiter » et derniers matchs, à droite les meilleurs talents).
/// </summary>
public partial class AccueilPage : UserControl
{
    private readonly Utilisateur _moi = Services.Moi!;

    public AccueilPage()
    {
        InitializeComponent();
        Bonjour.Text = $"Bonjour {_moi.Nom.Split(' ')[0]} 👋";
        Accroche.Text = DateTime.Today.ToString("dddd d MMMM yyyy", new System.Globalization.CultureInfo("fr-FR")) + " · " + _moi.Role switch
        {
            Role.Joueur => "ton score, ton classement et tes propositions",
            Role.Club => $"tableau de bord de {_moi.Club?.Nom}",
            Role.Recruteur => "les talents à suivre",
            _ => "vue d'ensemble de la plateforme",
        };
        foreach (var (libelle, cible) in RaccourcisDuRole())
        {
            var b = new Button { Content = libelle, Style = (Style)FindResource("BoutonClair"), Margin = new Thickness(8, 0, 0, 0) };
            b.Click += (_, _) => MainWindow.Courante?.AllerA(cible);
            Raccourcis.Children.Add(b);
        }
        Loaded += async (_, _) =>
        {
            try { await ChargerAsync(); }
            catch (Exception ex) { ColonneGauche.Children.Add(new TextBlock { Text = "Chargement impossible : " + ex.Message, Style = (Style)FindResource("Discret") }); }
        };
    }

    private IEnumerable<(string Libelle, string Cible)> RaccourcisDuRole() => _moi.Role switch
    {
        Role.Joueur => [("Ma fiche", "Ma fiche"), ("✨ Assistant IA", "Assistant IA")],
        Role.Club => [("+ Match", "Matchs"), ("Mes joueurs", "Mes joueurs"), ("✨ Assistant IA", "Assistant IA")],
        Role.Recruteur => [("Rechercher", "Recherche"), ("Favoris", "Favoris"), ("✨ Assistant IA", "Assistant IA")],
        _ => [("Comptes", "Comptes"), ("Signalements", "Signalements")],
    };

    private async Task ChargerAsync()
    {
        var c = await Services.Admin.ChiffresAsync();
        Chiffres.Children.Clear(); ColonneGauche.Children.Clear(); ColonneDroite.Children.Clear();
        var aTraiter = new List<(string Texte, string Cible)>();

        switch (_moi.Role)
        {
            case Role.Joueur when _moi.JoueurId is { } id && await Services.Joueurs.ChargerAsync(id) is { } j:
                var s = Classements.Calculer(j);
                var pos = await Services.Classement.PositionAsync(id);
                var attente = await Services.Propositions.EnAttenteAsync(id);
                Chiffre("📈 Mon score talent", s.Talent?.ToString("0.0") ?? "—", "Bleu", s.Tendance switch { Tendance.Hausse => "▲ en hausse", Tendance.Baisse => "▼ en baisse", _ => "sur 100" });
                Chiffre("🏆 Rang dans mon club", pos.RangClub is { } rc ? $"{rc}/{pos.TailleClub}" : "—", "Rouge", j.Club?.Nom ?? "Joueur libre");
                Chiffre("🌍 Rang dans la base", pos.RangBase is { } rb ? $"{rb}/{pos.TailleBase}" : "—", "Bleu", $"{pos.RangPairs}/{pos.TaillePairs} parmi les {pos.LibellePairs}");
                Chiffre("✉ Propositions en attente", attente.ToString(), attente > 0 ? "Vert" : "Rouge", $"{s.NbMatchs} matchs · {s.Buts} buts");
                if (attente > 0) aTraiter.Add(($"{attente} proposition(s) de recrutement à lire", "Propositions"));
                if (j.Tests.Count == 0) aTraiter.Add(("Aucun test physique : demande à ton club de les saisir", "Ma fiche"));
                break;
            case Role.Club:
                var effectif = await Services.Classement.ClassementAsync(_moi, new FiltreClassement(_moi.ClubId));
                var matchsClub = await Services.Matchs.ListeAsync(new FiltreMatchs(ClubId: _moi.ClubId));
                var notes = effectif.Where(l => l.Talent is not null).ToList();
                Chiffre("👕 Joueurs", effectif.Count.ToString(), "Bleu", "dans l'effectif");
                Chiffre("⚽ Matchs", matchsClub.Count(m => m.Etat == EtatMatch.Termine).ToString(), "Rouge", $"{matchsClub.Count(m => m.Etat == EtatMatch.Prevu)} programmé(s)");
                Chiffre("📈 Score moyen", notes.Count == 0 ? "—" : notes.Average(l => l.Talent!.Value).ToString("0.0"), "Bleu", "score talent de l'effectif");
                Chiffre("🔥 En progression", effectif.Count(l => l.Score.Tendance == Tendance.Hausse).ToString(), "Vert", "joueurs en hausse");
                var recues = (await Services.Propositions.RecuesParLeClubAsync(_moi.ClubId ?? 0)).Count(p => p.Statut == StatutProposition.EnAttente);
                if (recues > 0) aTraiter.Add(($"{recues} proposition(s) reçue(s) par tes joueurs", "Propositions"));
                var prevu = matchsClub.Where(m => m.Etat == EtatMatch.Prevu).OrderBy(m => m.Date).FirstOrDefault();
                if (prevu is not null) aTraiter.Add(($"Prochain match : {prevu.ClubDomicile!.Nom} - {prevu.ClubExterieur!.Nom}, le {prevu.Date:dd/MM}", "Matchs"));
                break;
            case Role.Recruteur:
                var favoris = await Services.Propositions.FavorisAsync(_moi.Id);
                var envoyees = await Services.Propositions.EnvoyeesAsync(_moi.Id);
                Chiffre("👕 Joueurs actifs", c.Joueurs.ToString(), "Bleu", $"dans {c.Clubs} clubs");
                Chiffre("⭐ Mes favoris", favoris.Count.ToString(), "Rouge", "joueurs suivis");
                Chiffre("✉ Propositions", envoyees.Count.ToString(), "Bleu", $"{envoyees.Count(p => p.Statut == StatutProposition.EnAttente)} en attente");
                Chiffre("✔ Acceptées", envoyees.Count(p => p.Statut == StatutProposition.Acceptee).ToString(), "Vert", "par les joueurs");
                foreach (var p in envoyees.Where(p => p.Statut != StatutProposition.EnAttente).Take(3))
                    aTraiter.Add(($"{p.Joueur} a {(p.Statut == StatutProposition.Acceptee ? "accepté" : "refusé")} ta proposition", "Propositions"));
                break;
            default:
                Chiffre("🛡 Comptes à valider", c.EnAttente.ToString(), c.EnAttente > 0 ? "Rouge" : "Vert", "clubs et recruteurs");
                Chiffre("🚩 Signalements", c.Signalements.ToString(), c.Signalements > 0 ? "Rouge" : "Vert", "propositions suspectes");
                Chiffre("🏟 Clubs · Joueurs", $"{c.Clubs} · {c.Joueurs}", "Bleu", $"{c.Recruteurs} recruteurs");
                Chiffre("⚽ Matchs · Propositions", $"{c.Matchs} · {c.Propositions}", "Bleu", $"{c.Desactives} compte(s) désactivé(s)");
                if (c.EnAttente > 0) aTraiter.Add(($"{c.EnAttente} compte(s) à valider", "Comptes"));
                if (c.Signalements > 0) aTraiter.Add(($"{c.Signalements} proposition(s) signalée(s) à vérifier", "Signalements"));
                break;
        }

        // Colonne gauche : à traiter + derniers matchs
        ColonneGauche.Children.Add(Carte("📋 À traiter", aTraiter.Count == 0
            ? [new TextBlock { Text = "✔ Rien d'urgent. Tout est à jour.", Foreground = Ui.Pinceau("Vert") }]
            : aTraiter.Select(a => Ligne("•  " + a.Texte, null, () => MainWindow.Courante?.AllerA(a.Cible)))));
        var filtre = Droits.EstJoueurIndependant(_moi) ? new FiltreMatchs(MesMatchs: _moi)
            : new FiltreMatchs(ClubId: _moi.Role is Role.Club or Role.Joueur ? _moi.ClubId : null);
        var matchs = (await Services.Matchs.ListeAsync(filtre)).Take(5);
        ColonneGauche.Children.Add(Carte("⚽ Derniers matchs", matchs.Select(m => Ligne(
            $"{m.ClubDomicile!.Nom}   {m.Score}   {m.ClubExterieur!.Nom}", $"{m.Date:dd/MM/yyyy} · {m.Competition} · {m.EtatTexte}", () => MatchDetailPage.Ouvrir(m.Id)))));

        // Colonne droite : meilleurs talents avec barre de score
        var top = (await Services.Classement.ClassementAsync(_moi, new FiltreClassement(SeulementVisibles: _moi.Role == Role.Recruteur))).Take(6);
        ColonneDroite.Children.Add(Carte("🏆 Meilleurs talents", top.Select(l => LigneTalent(l))));

        if (_moi.Role == Role.Admin) ColonneDroite.Children.Add(CarteDemo());
    }

    private void Chiffre(string libelle, string valeur, string couleur, string? detail)
    {
        var t = Ui.Tuile(libelle, valeur, couleur, detail);
        t.Width = double.NaN;
        Chiffres.Children.Add(t);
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

    private static Border Ligne(string titre, string? detail, Action ouvrir)
    {
        var pile = new StackPanel();
        pile.Children.Add(new TextBlock { Text = titre, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
        if (detail is not null) pile.Children.Add(new TextBlock { Text = detail, Foreground = Ui.Pinceau("GrisDiscret"), FontSize = 12 });
        return Cliquable(pile, ouvrir);
    }

    /// <summary>Rang, nom, poste et barre de score talent.</summary>
    private static Border LigneTalent(LigneClassement l)
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
        g.ColumnDefinitions.Add(new ColumnDefinition());
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.Children.Add(new TextBlock { Text = l.Rang?.ToString() ?? "", FontWeight = FontWeights.Bold, Foreground = Ui.Pinceau("BleuVif"), VerticalAlignment = VerticalAlignment.Center });
        var info = new StackPanel();
        info.Children.Add(new TextBlock { Text = l.Nom, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
        info.Children.Add(new TextBlock { Text = $"{l.Poste} · {l.Age} ans · {l.Club}", Foreground = Ui.Pinceau("GrisDiscret"), FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis });
        var barre = new Grid { Height = 4, Margin = new Thickness(0, 5, 0, 0) };
        barre.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(l.Talent ?? 0, 1), GridUnitType.Star) });
        barre.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(100 - (l.Talent ?? 0), 0.01), GridUnitType.Star) });
        barre.Children.Add(new Border { Background = Ui.Pinceau("Bleu"), CornerRadius = new CornerRadius(2) });
        var fond = new Border { Background = Ui.Pinceau("Bord"), CornerRadius = new CornerRadius(2) };
        Grid.SetColumn(fond, 1);
        barre.Children.Add(fond);
        info.Children.Add(barre);
        Grid.SetColumn(info, 1);
        g.Children.Add(info);
        var score = new TextBlock { Text = l.TalentTexte, FontSize = 18, FontWeight = FontWeights.Bold, Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(score, 2);
        g.Children.Add(score);
        return Cliquable(g, () => FicheJoueurPage.Ouvrir(l.JoueurId));
    }

    private static Border Cliquable(UIElement contenu, Action ouvrir)
    {
        var ligne = new Border { Child = contenu, Padding = new Thickness(10, 8, 10, 8), CornerRadius = new CornerRadius(10), Cursor = Cursors.Hand, Background = System.Windows.Media.Brushes.Transparent };
        ligne.MouseEnter += (_, _) => ligne.Background = Ui.Pinceau("Survol");
        ligne.MouseLeave += (_, _) => ligne.Background = System.Windows.Media.Brushes.Transparent;
        ligne.MouseLeftButtonUp += (_, _) => ouvrir();
        return ligne;
    }

    private Border CarteDemo()
    {
        var reset = new Button { Content = "Réinitialiser les données de démo", Style = (Style)FindResource("BoutonRouge"), HorizontalAlignment = HorizontalAlignment.Left };
        reset.Click += async (_, _) =>
        {
            if (!Ui.Confirmer("Effacer TOUTES les données et recréer les données de démonstration ?")) return;
            await using (var ctx = Services.Db()) await TalentScout.Bureau.Core.Data.DonneesDemo.ReinitialiserAsync(ctx);
            Ui.Info("Données de démonstration recréées. Reconnecte-toi.");
            Services.Moi = null;
            App.AfficherConnexion();
            MainWindow.Courante?.Close();
        };
        return Carte("Maintenance", [new TextBlock { Text = "Remet la base dans l'état de démonstration (pour une présentation).", Style = (Style)FindResource("Discret"), Margin = new Thickness(0, 0, 0, 10) }, reset]);
    }
}
