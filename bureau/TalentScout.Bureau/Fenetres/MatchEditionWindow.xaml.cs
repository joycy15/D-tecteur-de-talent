using System.IO;
using System.Windows;
using Microsoft.Win32;
using TalentScout.Bureau.Core.Models;
using TalentScout.Bureau.Core.Services;
using TalentScout.Bureau.Outils;

namespace TalentScout.Bureau.Fenetres;

/// <summary>Création / modification d'un match : équipe 1 contre équipe 2 (club de l'appli ou adversaire saisi à la main).
/// Le score vient de la chronologie ; il n'est corrigeable qu'en modification.</summary>
public partial class MatchEditionWindow : Window
{
    private readonly Match _match;
    private readonly bool _nouveau;
    /// <summary>Joueur indépendant : son équipe est écrite à la main (club hors application).</summary>
    private readonly bool _independant = Droits.EstJoueurIndependant(Services.Moi!);
    private string? _cheminVideo;
    public Match? MatchEnregistre { get; private set; }

    public MatchEditionWindow(Match? existant)
    {
        InitializeComponent();
        var moi = Services.Moi!;
        var annee = DateTime.Today.Month >= 8 ? DateTime.Today.Year : DateTime.Today.Year - 1;
        _nouveau = existant is null;
        _match = existant ?? new Match
        {
            Date = DateOnly.FromDateTime(DateTime.Today), Saison = $"{annee}-{annee + 1}",
            Competition = moi.Club?.Championnat ?? "", ClubDomicileId = moi.ClubId ?? 0,
        };
        Titre.Text = _nouveau ? "Nouveau match" : "Modifier le match";
        DateMatch.SelectedDate = _match.Date.ToDateTime(TimeOnly.MinValue);
        Competition.Text = _match.Competition; Saison.Text = _match.Saison; Lieu.Text = _match.Lieu;
        Termine.IsChecked = _match.Etat == EtatMatch.Termine;
        if (_independant)
        {
            LibelleEquipe1.Visibility = Equipe1.Visibility = Visibility.Collapsed;
            LibelleMonEquipe.Visibility = MonEquipe.Visibility = Visibility.Visible;
        }
        if (!_nouveau)
        {
            ZoneScore.Visibility = Visibility.Visible;
            ZoneVideo.Visibility = Visibility.Collapsed; // en modification : onglet « Vidéos » du match
            Buts1.Text = _match.ButsDomicile.ToString(); Buts2.Text = _match.ButsExterieur.ToString();
        }
        Loaded += async (_, _) =>
        {
            try
            {
                var clubs = await Services.Auth.ClubsValidesAsync(avecHorsAppli: true);
                Equipe1.ItemsSource = clubs.Where(c => !c.HorsAppli || c.Id == _match.ClubDomicileId).ToList();
                Equipe2.ItemsSource = clubs.Where(c => !c.HorsAppli).ToList();
                Equipe1.SelectedItem = clubs.FirstOrDefault(c => c.Id == _match.ClubDomicileId);
                if (_independant) MonEquipe.Text = clubs.FirstOrDefault(c => c.Id == _match.ClubDomicileId)?.Nom ?? "";
                var adv = clubs.FirstOrDefault(c => c.Id == _match.ClubExterieurId);
                if (adv?.HorsAppli == true) AdversaireLibre.Text = adv.Nom; else Equipe2.SelectedItem = adv;
            }
            catch (Exception ex) { Erreur.Text = "Impossible de charger les clubs : " + ex.Message; }
        };
        AdversaireLibre.TextChanged += (_, _) => { if (AdversaireLibre.Text.Length > 0) Equipe2.SelectedItem = null; };
        Equipe2.SelectionChanged += (_, _) => { if (Equipe2.SelectedItem is not null) AdversaireLibre.Text = ""; };
    }

    private void ChoisirVideo_Click(object sender, RoutedEventArgs e)
    {
        var dialogue = new OpenFileDialog { Title = "Vidéo du match", Filter = "Vidéos|*.mp4;*.mov;*.avi;*.mkv;*.wmv;*.m4v;*.webm|Tous les fichiers|*.*" };
        if (dialogue.ShowDialog() != true) return;
        var info = new FileInfo(dialogue.FileName);
        if (info.Length > MatchService.TailleMaxVideo) { Erreur.Text = "Cette vidéo dépasse 200 Mo : mets-la sur YouTube et colle le lien."; return; }
        _cheminVideo = info.FullName;
        LienVideo.Text = "";
        FichierVideo.Text = $"Fichier choisi : {info.Name} ({info.Length / 1024.0 / 1024.0:0.#} Mo)";
    }

    private async void Enregistrer_Click(object sender, RoutedEventArgs e)
    {
        Erreur.Text = "";
        if (_independant && MonEquipe.Text.Trim().Length == 0) { Erreur.Text = "Écris le nom de ton équipe."; return; }
        if (!_independant && Equipe1.SelectedItem is not Club) { Erreur.Text = "Choisis l'équipe 1."; return; }
        var nomLibre = AdversaireLibre.Text.Trim();
        if (Equipe2.SelectedItem is not Club && nomLibre.Length == 0) { Erreur.Text = "Choisis l'équipe 2 ou écris le nom de l'adversaire."; return; }
        var bd = _match.ButsDomicile; var be = _match.ButsExterieur;
        if (!_nouveau && (!int.TryParse(Buts1.Text, out bd) || !int.TryParse(Buts2.Text, out be))) { Erreur.Text = "Le score doit être un nombre."; return; }
        var lien = LienVideo.Text.Trim();
        if (_nouveau && _cheminVideo is null && lien.Length > 0 && MatchService.NormaliserLien(lien) is null)
        { Erreur.Text = "Le lien vidéo n'est pas valide. Exemple : https://www.youtube.com/watch?v=…"; return; }

        BoutonEnregistrer.IsEnabled = false;
        try
        {
            var eq1 = _independant ? await Services.Matchs.ClubAdversaireAsync(MonEquipe.Text) : (Club)Equipe1.SelectedItem!;
            var eq2 = Equipe2.SelectedItem as Club ?? await Services.Matchs.ClubAdversaireAsync(nomLibre);
            _match.ClubDomicileId = eq1.Id; _match.ClubExterieurId = eq2.Id; _match.ButsDomicile = bd; _match.ButsExterieur = be;
            _match.Date = DateOnly.FromDateTime(DateMatch.SelectedDate ?? DateTime.Today);
            _match.Competition = Competition.Text.Trim(); _match.Saison = Saison.Text.Trim(); _match.Lieu = Lieu.Text.Trim();
            _match.Etat = Termine.IsChecked == true ? EtatMatch.Termine : EtatMatch.Prevu;
            _match.ClubDomicile = _match.ClubExterieur = null; _match.Participations = []; _match.Evenements = []; _match.Videos = [];

            var r = await Services.Matchs.EnregistrerAsync(_match, Services.Moi!);
            if (!r.Ok) { Erreur.Text = r.Erreur; return; }
            MatchEnregistre = r.Valeur;

            if (_nouveau && (_cheminVideo is not null || lien.Length > 0))
            {
                Mouse(true);
                var v = new VideoMatch { MatchId = r.Valeur!.Id, Titre = "Vidéo du match", Url = _cheminVideo is null ? lien : null };
                if (_cheminVideo is not null) { v.NomFichier = Path.GetFileName(_cheminVideo); v.Titre = v.NomFichier; v.Contenu = await File.ReadAllBytesAsync(_cheminVideo); }
                if (await Services.Matchs.AjouterVideoAsync(v, Services.Moi!) is { } erreur)
                    Ui.Erreur("Le match est enregistré, mais pas la vidéo :\n" + erreur + "\n\nTu peux la rajouter dans l'onglet « Vidéos » du match.");
            }
            DialogResult = true;
        }
        catch (Exception ex) { Erreur.Text = "Erreur : " + (ex.InnerException?.Message ?? ex.Message); }
        finally { Mouse(false); BoutonEnregistrer.IsEnabled = true; }
    }

    private static void Mouse(bool attente) =>
        System.Windows.Input.Mouse.OverrideCursor = attente ? System.Windows.Input.Cursors.Wait : null;
}
