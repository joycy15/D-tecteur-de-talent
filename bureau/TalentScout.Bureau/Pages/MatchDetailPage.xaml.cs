using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using TalentScout.Bureau.Core.Models;
using TalentScout.Bureau.Core.Services;
using TalentScout.Bureau.Fenetres;
using TalentScout.Bureau.Outils;

namespace TalentScout.Bureau.Pages;

public sealed record LigneFeuille(Participation P, string Club)
{
    public string Statut => P.Titulaire ? "Titulaire" : "Remplaçant";
    public string Cartons => P.CartonsJaunes + P.CartonsRouges == 0 ? "" : $"{P.CartonsJaunes} J / {P.CartonsRouges} R — {P.MotifCartons}";
}

public sealed record LigneChrono(int Id, int Minute, string Libelle, string Joueur, string Club, string? Detail);

/// <summary>Détail d'un match : feuille de match, chronologie, comparaison des équipes, vidéos, notes.</summary>
public partial class MatchDetailPage : UserControl
{
    private readonly int _id;
    private Match? _match;
    private readonly Utilisateur _moi = Services.Moi!;

    private static readonly Dictionary<TypeEvenement, string> Libelles = new()
    {
        [TypeEvenement.But] = "⚽ But", [TypeEvenement.PasseDecisive] = "🅰 Passe décisive",
        [TypeEvenement.CartonJaune] = "🟨 Carton jaune", [TypeEvenement.CartonRouge] = "🟥 Carton rouge",
        [TypeEvenement.Remplacement] = "🔁 Remplacement", [TypeEvenement.Blessure] = "✚ Blessure",
    };

    public static void Ouvrir(int matchId) =>
        MainWindow.Courante?.Afficher("Match", "Feuille de match, chronologie, statistiques et vidéos", new MatchDetailPage(matchId));

    public MatchDetailPage(int matchId)
    {
        InitializeComponent();
        _id = matchId;
        TypeEvt.ItemsSource = Libelles;
        TypeEvt.DisplayMemberPath = "Value";
        TypeEvt.SelectedIndex = 0;
        Loaded += async (_, _) => await ChargerAsync();
    }

    private string NomClub(int clubId) => clubId == _match!.ClubDomicileId ? _match.ClubDomicile!.Nom : _match.ClubExterieur!.Nom;

    private async Task ChargerAsync()
    {
        _match = await Services.Matchs.ChargerAsync(_id);
        if (_match is null) { Content = new TextBlock { Text = "Match introuvable." }; return; }
        var m = _match;
        var modifiable = Droits.PeutModifierMatch(_moi, m);
        Infos.Text = $"{m.Competition} · {m.Saison} · {m.Date:dd/MM/yyyy} · {m.Lieu}" + (m.DeclareParJoueur ? " · Déclaré par le joueur (non vérifié par un club)" : "");
        NomDomicile.Text = m.ClubDomicile!.Nom; NomExterieur.Text = m.ClubExterieur!.Nom; Score.Text = m.Score;
        foreach (var bloc in new FrameworkElement[] { Actions, SaisieFeuille, SaisieChrono, SaisieVideo, BoutonNotes, BoutonSupprimerVideo })
            bloc.Visibility = modifiable ? Visibility.Visible : Visibility.Collapsed;
        Notes.IsReadOnly = !modifiable;
        Notes.Text = m.Notes ?? "";

        GrilleFeuille.ItemsSource = m.Participations.OrderBy(p => p.ClubId != m.ClubDomicileId).ThenByDescending(p => p.Titulaire)
            .Select(p => new LigneFeuille(p, NomClub(p.ClubId))).ToList();
        GrilleChrono.ItemsSource = m.Evenements.OrderBy(e => e.Minute).Select(e =>
            new LigneChrono(e.Id, e.Minute, Libelles[e.Type], e.NomAffiche, NomClub(e.ClubId), e.Detail)).ToList();
        var equipes = new[] { m.ClubDomicile!, m.ClubExterieur! }.Where(c => MatchService.PeutSaisirPour(_moi, m, c.Id)).ToList();
        EquipeEvt.ItemsSource = equipes;
        EquipeEvt.SelectedItem = equipes.FirstOrDefault(c => c.Id == _moi.ClubId) ?? equipes.FirstOrDefault();

        if (modifiable)
        {
            var effectif = new List<Joueur>();
            if (Droits.EstJoueurIndependant(_moi) && await Services.Joueurs.ChargerAsync(_moi.JoueurId!.Value) is { } moiJoueur)
                effectif.Add(moiJoueur); // il ne remplit que sa propre ligne
            else foreach (var clubId in new[] { m.ClubDomicileId, m.ClubExterieurId }.Where(c => MatchService.PeutSaisirPour(_moi, m, c)))
                effectif.AddRange(await Services.Joueurs.ListeAsync(_moi, new FiltreJoueurs(clubId)));
            JoueurFeuille.ItemsSource = effectif;
        }
        DessinerComparaison(m);
        GrilleVideos.ItemsSource = await Services.Matchs.VideosAsync(_id);
    }

    /// <summary>Barres face à face : rouge pour le club à domicile, bleu pour l'extérieur.</summary>
    private void DessinerComparaison(Match m)
    {
        Comparaison.Children.Clear();
        var entete = new Grid { Margin = new Thickness(0, 0, 0, 14) };
        entete.Children.Add(new TextBlock { Text = m.ClubDomicile!.Nom, FontWeight = FontWeights.Bold, Foreground = Ui.Pinceau("Rouge") });
        entete.Children.Add(new TextBlock { Text = m.ClubExterieur!.Nom, FontWeight = FontWeights.Bold, Foreground = Ui.Pinceau("Bleu"), HorizontalAlignment = HorizontalAlignment.Right });
        Comparaison.Children.Add(entete);
        foreach (var l in MatchService.Comparer(m))
        {
            var total = Math.Max(l.Domicile + l.Exterieur, 0.0001);
            var bloc = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            var titre = new Grid();
            titre.Children.Add(new TextBlock { Text = l.Domicile.ToString("0.#"), FontWeight = FontWeights.SemiBold });
            titre.Children.Add(new TextBlock { Text = l.Statistique, Foreground = Ui.Pinceau("GrisDiscret"), HorizontalAlignment = HorizontalAlignment.Center });
            titre.Children.Add(new TextBlock { Text = l.Exterieur.ToString("0.#"), FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Right });
            var barres = new Grid { Height = 8, Margin = new Thickness(0, 4, 0, 0) };
            barres.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(l.Domicile / total, 0.001), GridUnitType.Star) });
            barres.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(4) });
            barres.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(l.Exterieur / total, 0.001), GridUnitType.Star) });
            barres.Children.Add(new Border { Background = Ui.Pinceau("Rouge"), CornerRadius = new CornerRadius(4) });
            var droite = new Border { Background = Ui.Pinceau("Bleu"), CornerRadius = new CornerRadius(4) };
            Grid.SetColumn(droite, 2);
            barres.Children.Add(droite);
            bloc.Children.Add(titre);
            bloc.Children.Add(barres);
            Comparaison.Children.Add(bloc);
        }
    }

    private static int Entier(TextBox t) => int.TryParse(t.Text, out var n) ? n : 0;

    // ----- Feuille de match -----

    private void GrilleFeuille_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (GrilleFeuille.SelectedItem is not LigneFeuille { P: var p } || JoueurFeuille.ItemsSource is not List<Joueur> effectif) return;
        JoueurFeuille.SelectedItem = effectif.FirstOrDefault(j => j.Id == p.JoueurId);
        Minutes.Text = p.Minutes.ToString(); Note.Text = p.Note.ToString(); PassesCles.Text = p.PassesCles.ToString();
        Tacles.Text = p.TaclesGagnes.ToString(); Interceptions.Text = p.Interceptions.ToString(); Titulaire.IsChecked = p.Titulaire;
    }

    private async void EnregistrerLigne_Click(object sender, RoutedEventArgs e)
    {
        if (JoueurFeuille.SelectedItem is not Joueur j) { Ui.Erreur("Choisis un joueur."); return; }
        if (!double.TryParse(Note.Text.Replace('.', ','), out var note)) { Ui.Erreur("La note doit être un nombre (ex. 6,5)."); return; }
        var p = new Participation
        {
            MatchId = _id, JoueurId = j.Id, Minutes = Entier(Minutes), Note = note, PassesCles = Entier(PassesCles),
            TaclesGagnes = Entier(Tacles), Interceptions = Entier(Interceptions), Titulaire = Titulaire.IsChecked == true,
        };
        if (await Services.Matchs.EnregistrerParticipationAsync(p, _moi) is { } erreur) { Ui.Erreur(erreur); return; }
        await ChargerAsync();
    }

    private async void RetirerLigne_Click(object sender, RoutedEventArgs e)
    {
        if (GrilleFeuille.SelectedItem is not LigneFeuille l) { Ui.Erreur("Sélectionne la ligne du joueur."); return; }
        if (!Ui.Confirmer($"{l.P.Joueur!.NomComplet} n'a pas joué ? Sa ligne et ses événements seront retirés.")) return;
        if (await Services.Matchs.RetirerParticipationAsync(l.P.Id, _moi) is { } erreur) Ui.Erreur(erreur);
        await ChargerAsync();
    }

    // ----- Chronologie -----

    /// <summary>Les joueurs proposés sont ceux de l'équipe choisie qui ont joué ; pour un club hors appli, on écrit le nom.</summary>
    private void EquipeEvt_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_match is null || EquipeEvt.SelectedItem is not Club c) { JoueurEvt.ItemsSource = null; return; }
        var joueurs = _match.Participations.Where(p => p.ClubId == c.Id).OrderBy(p => p.Joueur!.Nom).ToList();
        JoueurEvt.ItemsSource = joueurs;
        JoueurEvt.IsEnabled = joueurs.Count > 0;
        if (joueurs.Count == 0) NomEvt.Focus();
    }

    private async void AjouterEvt_Click(object sender, RoutedEventArgs e)
    {
        if (TypeEvt.SelectedItem is not KeyValuePair<TypeEvenement, string> choix) return;
        if (EquipeEvt.SelectedItem is not Club equipe) { Ui.Erreur("Choisis l'équipe."); return; }
        var participant = string.IsNullOrWhiteSpace(NomEvt.Text) ? JoueurEvt.SelectedItem as Participation : null;
        var evt = new EvenementMatch
        {
            MatchId = _id, Minute = Entier(MinuteEvt), Type = choix.Key, JoueurId = participant?.JoueurId,
            NomJoueurLibre = participant is null ? NomEvt.Text : null, ClubId = equipe.Id, Detail = DetailEvt.Text,
        };
        if (await Services.Matchs.AjouterEvenementAsync(evt, _moi) is { } erreur) { Ui.Erreur(erreur); return; }
        MinuteEvt.Clear(); DetailEvt.Clear(); NomEvt.Clear();
        await ChargerAsync();
    }

    private async void SupprimerEvt_Click(object sender, RoutedEventArgs e)
    {
        if (GrilleChrono.SelectedItem is not LigneChrono l) { Ui.Erreur("Sélectionne un événement."); return; }
        if (await Services.Matchs.SupprimerEvenementAsync(l.Id, _moi) is { } erreur) Ui.Erreur(erreur);
        await ChargerAsync();
    }

    // ----- Vidéos -----

    private async void AjouterLien_Click(object sender, RoutedEventArgs e)
    {
        var v = new VideoMatch { MatchId = _id, Titre = TitreVideo.Text.Trim(), Url = UrlVideo.Text.Trim() };
        if (await Services.Matchs.AjouterVideoAsync(v, _moi) is { } erreur) { Ui.Erreur(erreur); return; }
        TitreVideo.Clear(); UrlVideo.Clear();
        await ChargerAsync();
        Ui.Info("Lien vidéo ajouté.");
    }

    private async void ImporterVideo_Click(object sender, RoutedEventArgs e)
    {
        var dialogue = new OpenFileDialog { Title = "Vidéo du match", Filter = "Vidéos|*.mp4;*.mov;*.avi;*.mkv;*.wmv;*.m4v;*.webm|Tous les fichiers|*.*" };
        if (dialogue.ShowDialog() != true) return;
        var info = new FileInfo(dialogue.FileName);
        if (info.Length > MatchService.TailleMaxVideo) { Ui.Erreur("La vidéo dépasse 200 Mo : mets-la sur YouTube et ajoute le lien."); return; }
        System.Windows.Input.Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;
        string? erreur;
        try
        {
            var v = new VideoMatch
            {
                MatchId = _id, Titre = string.IsNullOrWhiteSpace(TitreVideo.Text) ? info.Name : TitreVideo.Text.Trim(),
                NomFichier = info.Name, Contenu = await File.ReadAllBytesAsync(info.FullName),
            };
            erreur = await Services.Matchs.AjouterVideoAsync(v, _moi);
        }
        catch (Exception ex) { erreur = "Lecture du fichier impossible : " + ex.Message; }
        finally { System.Windows.Input.Mouse.OverrideCursor = null; }
        if (erreur is not null) { Ui.Erreur(erreur); return; }
        TitreVideo.Clear();
        await ChargerAsync();
        Ui.Info($"Vidéo « {info.Name} » importée.");
    }

    private async void OuvrirVideo_Click(object sender, RoutedEventArgs e)
    {
        if (GrilleVideos.SelectedItem is not InfoVideo v) { if (sender is Button) Ui.Erreur("Sélectionne une vidéo."); return; }
        await Ui.OuvrirVideoAsync(v);
    }

    private async void SupprimerVideo_Click(object sender, RoutedEventArgs e)
    {
        if (GrilleVideos.SelectedItem is not InfoVideo v || !Ui.Confirmer($"Supprimer la vidéo « {v.Titre} » ?")) return;
        if (await Services.Matchs.SupprimerVideoAsync(v.Id, _moi) is { } erreur) Ui.Erreur(erreur);
        await ChargerAsync();
    }

    // ----- Infos -----

    private async void EnregistrerNotes_Click(object sender, RoutedEventArgs e)
    {
        var m = await Services.Matchs.ChargerAsync(_id);
        if (m is null) return;
        m.Notes = Notes.Text;
        m.ClubDomicile = m.ClubExterieur = null; m.Participations = []; m.Evenements = [];
        var r = await Services.Matchs.EnregistrerAsync(m, _moi);
        if (!r.Ok) Ui.Erreur(r.Erreur!); else Ui.Info("Notes enregistrées.");
    }

    private async void Modifier_Click(object sender, RoutedEventArgs e)
    {
        var m = await Services.Matchs.ChargerAsync(_id);
        if (m is null) return;
        new MatchEditionWindow(m) { Owner = Window.GetWindow(this) }.ShowDialog();
        await ChargerAsync();
    }

    private async void Supprimer_Click(object sender, RoutedEventArgs e)
    {
        if (!Ui.Confirmer("Supprimer ce match, sa feuille de match, sa chronologie et ses vidéos ?")) return;
        if (await Services.Matchs.SupprimerAsync(_id, _moi) is { } erreur) { Ui.Erreur(erreur); return; }
        if (MainWindow.Courante?.Revenir() != true) MainWindow.Courante?.Afficher("Matchs", "", new MatchsPage(), empiler: false);
    }
}
