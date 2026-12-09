using System.Windows;
using System.Windows.Controls;
using TalentScout.Bureau.Core.Models;
using TalentScout.Bureau.Core.Services;
using TalentScout.Bureau.Fenetres;
using TalentScout.Bureau.Outils;

namespace TalentScout.Bureau.Pages;

public sealed record LigneMatchJoueur(int MatchId, DateOnly Date, string Affiche, string Competition, int Minutes, int Buts, int Passes, string Cartons, double Note, string Source = "Club");
public sealed record LigneTest(int Id, DateOnly Date, string Libelle, string Resultat, double Note, string? Commentaire, string Source = "Club");

/// <summary>Fiche d'un joueur : identité, matchs joués, tests physiques (puis score, classements, courbes).</summary>
public partial class FicheJoueurPage : UserControl
{
    private readonly int _id;
    private Joueur? _joueur;
    private readonly Utilisateur _moi = Services.Moi!;

    public static void Ouvrir(int joueurId) =>
        MainWindow.Courante?.Afficher("Fiche joueur", "Statistiques, tests physiques et évolution", new FicheJoueurPage(joueurId));

    // Courbes créées dans le code (voir App.xaml.cs : pas de type du projet dans le XAML).
    private readonly Courbe CourbeMatchs = new(), CourbeTests = new();

    public FicheJoueurPage(int joueurId)
    {
        InitializeComponent();
        ZoneCourbeMatchs.Content = CourbeMatchs;
        ZoneCourbeTests.Content = CourbeTests;
        _id = joueurId;
        TypeTest.ItemsSource = CriteresTests.Tous;
        CritereCourbe.ItemsSource = CriteresTests.Tous;
        CritereCourbe.SelectedIndex = 0;
        TypeTest.SelectedIndex = 0;
        DateTest.SelectedDate = DateTime.Today;
        Loaded += async (_, _) => await ChargerAsync();
    }

    private async Task ChargerAsync()
    {
        _joueur = await Services.Joueurs.ChargerAsync(_id);
        if (_joueur is null || !Droits.PeutVoirJoueur(_moi, _joueur)) { Content = new TextBlock { Text = "Fiche non disponible." }; return; }
        var j = _joueur;
        var modifiable = Droits.PeutModifierJoueur(_moi, j);
        Photo.Content = Ui.Avatar(j.Photo, j.NomComplet, 96);
        NomJoueur.Text = j.NomComplet + (j.NumeroMaillot is { } n ? $"  #{n}" : "");
        Ligne1.Text = $"{j.Poste} · {j.Age} ans · {j.Club?.Nom ?? "Sans club"}";
        Ligne2.Text = $"Pied {j.PiedFort.ToLower()}" + (j.TailleCm is { } t ? $" · {t} cm" : "") + (j.PoidsKg is { } p ? $" · {p} kg" : "")
                      + (string.IsNullOrEmpty(j.Nationalite) ? "" : $" · {j.Nationalite}")
                      + $" · né le {j.DateNaissance:dd/MM/yyyy}" + (string.IsNullOrEmpty(j.Email) ? "" : $" · ✉ {j.Email}");
        Badges.Children.Clear();
        if (!j.VisibleRecruteurs) Badges.Children.Add(Badge("Désactivé par l'administrateur", "RougeClair", "Rouge"));
        Actions.Visibility = modifiable ? Visibility.Visible : Visibility.Collapsed;
        BoutonSupprimerJoueur.Visibility = _moi.Role == Role.Club ? Visibility.Visible : Visibility.Collapsed;
        SaisieTest.Visibility = modifiable ? Visibility.Visible : Visibility.Collapsed;

        GrilleMatchs.ItemsSource = j.Participations.OrderByDescending(x => x.Match!.Date).Select(x => new LigneMatchJoueur(
            x.MatchId, x.Match!.Date, x.Match.Affiche, x.Match.Competition, x.Minutes, x.Buts, x.PassesDecisives,
            x.CartonsJaunes + x.CartonsRouges == 0 ? "" : $"{x.CartonsJaunes} J / {x.CartonsRouges} R — {x.MotifCartons}", x.Note,
            x.Match.DeclareParJoueur ? "Déclaré par le joueur" : "Club")).ToList();
        GrilleTests.ItemsSource = j.Tests.OrderByDescending(x => x.Date).ThenBy(x => x.Type).Select(x =>
        {
            var c = CriteresTests.De(x.Type);
            return new LigneTest(x.Id, x.Date, c.Libelle, $"{x.Valeur} {c.Unite}", c.Note(x.Valeur), x.Commentaire, x.DeclareParJoueur ? "Déclaré par le joueur" : "Club");
        }).ToList();
        await ChargerVideosAsync(j);
        await ApresChargementAsync(j);
    }

    private async Task ChargerVideosAsync(Joueur j)
    {
        var videos = await Services.Matchs.ToutesVideosDuJoueurAsync(j.Id);
        GrilleVideos.ItemsSource = videos;
        AucuneVideo.Visibility = videos.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        var gerer = MatchService.PeutGererVideosJoueur(_moi, j);
        SaisieVideo.Visibility = gerer ? Visibility.Visible : Visibility.Collapsed;
        BoutonSupprimerVideo.Visibility = gerer || _moi.Role == Role.Admin ? Visibility.Visible : Visibility.Collapsed;
        if (GenreVideo.ItemsSource is null) { GenreVideo.ItemsSource = MatchService.GenresVideo; GenreVideo.SelectedIndex = 0; }
    }

    private async void AjouterLienVideo_Click(object sender, RoutedEventArgs e)
    {
        if (_joueur is null) return;
        var v = new VideoJoueur { JoueurId = _joueur.Id, Titre = TitreVideo.Text.Trim(), Genre = GenreVideo.SelectedItem as string ?? "Autre", Url = LienVideo.Text };
        if (await Services.Matchs.AjouterVideoJoueurAsync(v, _moi) is { } erreur) { Ui.Erreur(erreur); return; }
        TitreVideo.Clear(); LienVideo.Clear();
        await ChargerVideosAsync(_joueur);
    }

    private async void ImporterVideo_Click(object sender, RoutedEventArgs e)
    {
        if (_joueur is null) return;
        var dialogue = new Microsoft.Win32.OpenFileDialog { Title = "Vidéo du joueur", Filter = "Vidéos|*.mp4;*.mov;*.avi;*.mkv;*.wmv;*.m4v;*.webm|Tous les fichiers|*.*" };
        if (dialogue.ShowDialog() != true) return;
        var info = new System.IO.FileInfo(dialogue.FileName);
        if (info.Length > MatchService.TailleMaxVideo) { Ui.Erreur("La vidéo dépasse 200 Mo : mets-la sur YouTube et ajoute le lien."); return; }
        string? erreur;
        System.Windows.Input.Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;
        try
        {
            erreur = await Services.Matchs.AjouterVideoJoueurAsync(new VideoJoueur
            {
                JoueurId = _joueur.Id, Titre = string.IsNullOrWhiteSpace(TitreVideo.Text) ? info.Name : TitreVideo.Text.Trim(),
                Genre = GenreVideo.SelectedItem as string ?? "Autre", NomFichier = info.Name, Contenu = await System.IO.File.ReadAllBytesAsync(info.FullName),
            }, _moi);
        }
        catch (Exception ex) { erreur = "Lecture du fichier impossible : " + ex.Message; }
        finally { System.Windows.Input.Mouse.OverrideCursor = null; }
        if (erreur is not null) { Ui.Erreur(erreur); return; }
        TitreVideo.Clear();
        await ChargerVideosAsync(_joueur);
    }

    private async void SupprimerVideo_Click(object sender, RoutedEventArgs e)
    {
        if (_joueur is null || GrilleVideos.SelectedItem is not InfoVideo v) { Ui.Erreur("Sélectionne une vidéo."); return; }
        if (!v.DuJoueur) { Ui.Erreur("Cette vidéo appartient au match : supprime-la depuis l'onglet « Vidéos » du match."); return; }
        if (!Ui.Confirmer($"Supprimer la vidéo « {v.Titre} » ?")) return;
        if (await Services.Matchs.SupprimerVideoJoueurAsync(v.Id, _moi) is { } erreur) { Ui.Erreur(erreur); return; }
        await ChargerVideosAsync(_joueur);
    }

    private async void RegarderVideo_Click(object sender, RoutedEventArgs e)
    {
        if (GrilleVideos.SelectedItem is InfoVideo v) await Ui.OuvrirVideoAsync(v);
        else if (sender is Button) Ui.Erreur("Sélectionne une vidéo.");
    }

    private void OuvrirMatchVideo_Click(object sender, RoutedEventArgs e)
    {
        if (GrilleVideos.SelectedItem is InfoVideo { DuJoueur: false } v) MatchDetailPage.Ouvrir(v.MatchId);
        else Ui.Erreur("Sélectionne une vidéo de match.");
    }

    /// <summary>Score, rangs, comparaison et courbes.</summary>
    private async Task ApresChargementAsync(Joueur j)
    {
        var score = Classements.Calculer(j);
        TuilesScore.Children.Clear();
        TuilesScore.Children.Add(Ui.Tuile("Score talent", Texte(score.Talent), "Rouge", "sur 100"));
        TuilesScore.Children.Add(Ui.Tuile("Score des matchs", Texte(score.Matchs), "Bleu", $"{score.NbMatchs} matchs · {score.Buts} buts · {score.Passes} passes D."));
        TuilesScore.Children.Add(Ui.Tuile("Tests physiques", Texte(score.Tests), "Bleu", "dernier test de chaque critère"));
        TuilesScore.Children.Add(Ui.Tuile("Tendance", score.Tendance switch { Tendance.Hausse => "▲", Tendance.Baisse => "▼", _ => "—" },
            score.Tendance == Tendance.Baisse ? "Rouge" : "Bleu",
            score.Tendance switch { Tendance.Hausse => "en hausse sur les derniers matchs", Tendance.Baisse => "en baisse sur les derniers matchs", _ => "au moins 4 matchs nécessaires" }));

        await ActionsExternesAsync(j);
        var pos = await Services.Classement.PositionAsync(j.Id);
        TuilesRang.Children.Clear();
        TuilesRang.Children.Add(Ui.Tuile("Rang dans son club", Rang(pos.RangClub, pos.TailleClub), "Rouge", j.Club?.Nom));
        TuilesRang.Children.Add(Ui.Tuile("Rang dans toute la base", Rang(pos.RangBase, pos.TailleBase), "Bleu", "tous les joueurs"));
        TuilesRang.Children.Add(Ui.Tuile("Rang parmi ses pairs", Rang(pos.RangPairs, pos.TaillePairs), "Rouge", pos.LibellePairs));

        var (club, toute) = await Services.Classement.MoyennesAsync(j.ClubId);
        Comparaison.Children.Clear();
        Comparaison.Children.Add(Legende());
        Barres("Score talent", score.Talent, club.Talent, toute.Talent, 100);
        Barres("Score des matchs", score.Matchs, club.Matchs, toute.Matchs, 100);
        Barres("Tests physiques", score.Tests, club.Tests, toute.Tests, 100);
        Barres("Note moyenne /10", score.NoteMoyenne, club.NoteMoyenne, toute.NoteMoyenne, 10);
        Barres("Buts", score.Buts, club.Buts, toute.Buts, Math.Max(1, new[] { score.Buts, club.Buts, toute.Buts }.Max()));
        Barres("Passes décisives", score.Passes, club.Passes, toute.Passes, Math.Max(1, new[] { score.Passes, club.Passes, toute.Passes }.Max()));

        CourbeMatchs.Afficher([
            new Serie("Note du match (x10)", Classements.CourbeNotes(j).Select(p => p with { Valeur = p.Valeur * 10 }).ToList(), Ui.Pinceau("Rouge")),
            new Serie("Score de forme (5 derniers matchs)", Classements.CourbeScoreMatchs(j), Ui.Pinceau("Bleu")),
        ], 0, 100);
        CritereCourbe_Changed(this, null!);
    }

    /// <summary>Boutons pour un club adverse ou un recruteur : proposition de recrutement et favoris.</summary>
    private async Task ActionsExternesAsync(Joueur j)
    {
        ActionsExternes.Children.Clear();
        if (Droits.PeutActiverJoueur(_moi))
        {
            var bascule = new Button
            {
                Content = j.VisibleRecruteurs ? "Désactiver le joueur" : "Réactiver le joueur",
                Style = (Style)FindResource(j.VisibleRecruteurs ? "BoutonRouge" : "Button"), Margin = new Thickness(0, 0, 0, 8),
            };
            bascule.Click += async (_, _) =>
            {
                var actif = !j.VisibleRecruteurs;
                if (!actif && !Ui.Confirmer($"Désactiver {j.NomComplet} ? Il ne sera plus visible par les recruteurs et les autres clubs.")) return;
                if (await Services.Joueurs.ActiverAsync(j.Id, actif, _moi) is { } err) { Ui.Erreur(err); return; }
                await ChargerAsync();
            };
            ActionsExternes.Children.Add(bascule);
        }
        if (Droits.PeutProposer(_moi, j))
        {
            var proposer = new Button { Content = "Envoyer une proposition", Style = (Style)FindResource("BoutonRouge"), Margin = new Thickness(0, 0, 0, 8) };
            proposer.Click += (_, _) =>
            {
                if (new PropositionWindow(j) { Owner = Window.GetWindow(this) }.ShowDialog() == true)
                    Ui.Info("Proposition envoyée. Le joueur la verra dans ses propositions.");
            };
            ActionsExternes.Children.Add(proposer);
        }
        if (_moi.Role is Role.Recruteur or Role.Club && !Droits.EstStaffDuClub(_moi, j.ClubId))
        {
            var email = new Button { Content = "✉ Contacter par e-mail", Style = (Style)FindResource("BoutonClair"), Margin = new Thickness(0, 0, 0, 8) };
            email.Click += async (_, _) => Ui.Courriel(await Services.Propositions.EmailsPourJoueurAsync(j.Id),
                $"Prise de contact — {j.NomComplet} (éclosion)",
                $"Bonjour,\n\nJ'ai vu le profil de {j.NomComplet} ({j.Poste}, {j.Age} ans) sur éclosion et je souhaiterais échanger avec vous.\n\n{PropositionService.NomExpediteur(_moi)}\n{_moi.Email}");
            ActionsExternes.Children.Add(email);
        }
        var conseils = _moi.JoueurId == j.Id || Droits.EstStaffDuClub(_moi, j.ClubId);
        var ia = new Button { Content = conseils ? "✨ Conseils IA" : "✨ Fiche résumé IA", Margin = new Thickness(0, 0, 0, 8) };
        ia.Click += async (_, _) => Ui.AfficherIa(conseils ? $"Conseils pour {j.NomComplet}" : $"Fiche résumé de {j.NomComplet}",
            await Ui.AvecAttente(() => conseils ? Services.Ia.ConseilsJoueurAsync(j) : Services.Ia.FicheResumeAsync(j)));
        ActionsExternes.Children.Add(ia);
        if (_moi.Role == Role.Recruteur)
        {
            var favori = new Button { Style = (Style)FindResource("BoutonClair"), Margin = new Thickness(0) };
            void Libelle(bool estFavori) => favori.Content = estFavori ? "★ Dans mes favoris" : "☆ Ajouter aux favoris";
            Libelle(await Services.Propositions.EstFavoriAsync(_moi.Id, j.Id));
            favori.Click += async (_, _) => Libelle(await Services.Propositions.BasculerFavoriAsync(_moi.Id, j.Id));
            ActionsExternes.Children.Add(favori);
        }
    }

    private static string Texte(double? v) => v?.ToString("0.0") ?? "—";
    private static string Rang(int? rang, int taille) => rang is null ? "—" : $"{rang}{(rang == 1 ? "er" : "e")} / {taille}";

    private static StackPanel Legende()
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
        foreach (var (nom, couleur) in new[] { ("Joueur", "Rouge"), ("Moyenne du club", "Bleu"), ("Moyenne de la base", "GrisDiscret") })
            p.Children.Add(new TextBlock { Text = "■ " + nom, Foreground = Ui.Pinceau(couleur), Margin = new Thickness(0, 0, 18, 0), FontWeight = FontWeights.SemiBold });
        return p;
    }

    /// <summary>Trois barres horizontales : joueur, moyenne du club, moyenne de la base.</summary>
    private void Barres(string titre, double? joueur, double? club, double? toute, double max)
    {
        var bloc = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
        bloc.Children.Add(new TextBlock { Text = titre, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) });
        foreach (var (valeur, couleur) in new[] { (joueur, "Rouge"), (club, "Bleu"), (toute, "GrisDiscret") })
        {
            var ligne = new DockPanel { Margin = new Thickness(0, 1, 0, 1) };
            var texte = new TextBlock { Text = valeur?.ToString("0.#") ?? "—", Width = 50, TextAlignment = TextAlignment.Right, FontSize = 12 };
            DockPanel.SetDock(texte, Dock.Right);
            ligne.Children.Add(texte);
            var largeur = Math.Clamp((valeur ?? 0) / max, 0, 1) * 640;
            ligne.Children.Add(new Border { Height = 10, Width = Math.Max(2, largeur), CornerRadius = new CornerRadius(5), Background = Ui.Pinceau(couleur), HorizontalAlignment = HorizontalAlignment.Left });
            bloc.Children.Add(ligne);
        }
        Comparaison.Children.Add(bloc);
    }

    private void CritereCourbe_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_joueur is null || CritereCourbe.SelectedItem is not CritereTest c) return;
        CourbeTests.Afficher([new Serie($"{c.Libelle} ({c.Unite}{(c.PlusPetitEstMieux ? ", plus bas = mieux" : "")})",
            Classements.CourbeTest(_joueur, c.Type), Ui.Pinceau("Bleu"))], unite: c.Unite);
    }

    private static Border Badge(string texte, string fond, string couleur) => new()
    {
        Background = Ui.Pinceau(fond), CornerRadius = new CornerRadius(8), Padding = new Thickness(8, 3, 8, 3), Margin = new Thickness(0, 0, 6, 0),
        Child = new TextBlock { Text = texte, Foreground = Ui.Pinceau(couleur), FontSize = 12, FontWeight = FontWeights.SemiBold },
    };

    private void TypeTest_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (TypeTest.SelectedItem is CritereTest c && UniteTest is not null)
            UniteTest.Content = $"Valeur ({c.Unite}{(c.PlusPetitEstMieux ? ", plus bas = mieux" : "")})";
    }

    private async void AjouterTest_Click(object sender, RoutedEventArgs e)
    {
        if (!double.TryParse(ValeurTest.Text.Replace('.', ','), out var valeur) &&
            !double.TryParse(ValeurTest.Text, System.Globalization.CultureInfo.InvariantCulture, out valeur))
        { Ui.Erreur("Saisis une valeur numérique (ex. 4,35)."); return; }
        var test = new TestPhysique
        {
            JoueurId = _id, Type = ((CritereTest)TypeTest.SelectedItem).Type, Valeur = valeur,
            Date = DateOnly.FromDateTime(DateTest.SelectedDate ?? DateTime.Today), Commentaire = CommentaireTest.Text,
        };
        if (await Services.Joueurs.AjouterTestAsync(test, _moi) is { } erreur) { Ui.Erreur(erreur); return; }
        ValeurTest.Clear(); CommentaireTest.Clear();
        await ChargerAsync();
    }

    private async void SupprimerTest_Click(object sender, RoutedEventArgs e)
    {
        if (GrilleTests.SelectedItem is not LigneTest t) { Ui.Erreur("Sélectionne un test."); return; }
        if (await Services.Joueurs.SupprimerTestAsync(t.Id, _moi) is { } erreur) Ui.Erreur(erreur);
        await ChargerAsync();
    }

    private async void Modifier_Click(object sender, RoutedEventArgs e)
    {
        if (_joueur is null) return;
        var fenetre = new JoueurEditionWindow(_joueur) { Owner = Window.GetWindow(this) };
        fenetre.ShowDialog();
        await ChargerAsync(); // recharge aussi après « Annuler » pour effacer les changements non enregistrés
    }

    private async void Supprimer_Click(object sender, RoutedEventArgs e)
    {
        if (_joueur is null || !Ui.Confirmer($"Supprimer {_joueur.NomComplet} et toutes ses statistiques ?")) return;
        if (await Services.Joueurs.SupprimerAsync(_id, _moi) is { } erreur) { Ui.Erreur(erreur); return; }
        if (MainWindow.Courante?.Revenir() != true) MainWindow.Courante?.Afficher("Joueurs", "", new JoueursPage(_moi.Role == Role.Club), empiler: false);
    }
}
