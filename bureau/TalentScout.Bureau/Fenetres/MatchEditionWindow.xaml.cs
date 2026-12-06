using System.Windows;
using TalentScout.Bureau.Core.Models;

namespace TalentScout.Bureau.Fenetres;

public partial class MatchEditionWindow : Window
{
    private readonly Match _match;
    public Match? MatchEnregistre { get; private set; }

    public MatchEditionWindow(Match? existant)
    {
        InitializeComponent();
        var moi = Services.Moi!;
        var annee = DateTime.Today.Month >= 8 ? DateTime.Today.Year : DateTime.Today.Year - 1;
        _match = existant ?? new Match
        {
            Date = DateOnly.FromDateTime(DateTime.Today), Saison = $"{annee}-{annee + 1}",
            Competition = moi.Club?.Championnat ?? "", ClubDomicileId = moi.ClubId ?? 0,
        };
        Titre.Text = existant is null ? "Nouveau match" : "Modifier le match";
        DateMatch.SelectedDate = _match.Date.ToDateTime(TimeOnly.MinValue);
        Competition.Text = _match.Competition; Saison.Text = _match.Saison; Lieu.Text = _match.Lieu;
        ButsDom.Text = _match.ButsDomicile.ToString(); ButsExt.Text = _match.ButsExterieur.ToString();
        Termine.IsChecked = _match.Etat == EtatMatch.Termine;
        Loaded += async (_, _) =>
        {
            var clubs = await Services.Auth.ClubsValidesAsync();
            Domicile.ItemsSource = clubs; Exterieur.ItemsSource = clubs;
            Domicile.SelectedItem = clubs.FirstOrDefault(c => c.Id == _match.ClubDomicileId);
            Exterieur.SelectedItem = clubs.FirstOrDefault(c => c.Id == _match.ClubExterieurId);
        };
    }

    private async void Enregistrer_Click(object sender, RoutedEventArgs e)
    {
        if (Domicile.SelectedItem is not Club dom || Exterieur.SelectedItem is not Club ext) { Erreur.Text = "Choisis les deux clubs."; return; }
        if (!int.TryParse(ButsDom.Text, out var bd) || !int.TryParse(ButsExt.Text, out var be)) { Erreur.Text = "Le score doit être un nombre."; return; }
        _match.ClubDomicileId = dom.Id; _match.ClubExterieurId = ext.Id; _match.ButsDomicile = bd; _match.ButsExterieur = be;
        _match.Date = DateOnly.FromDateTime(DateMatch.SelectedDate ?? DateTime.Today);
        _match.Competition = Competition.Text.Trim(); _match.Saison = Saison.Text.Trim(); _match.Lieu = Lieu.Text.Trim();
        _match.Etat = Termine.IsChecked == true ? EtatMatch.Termine : EtatMatch.Prevu;
        _match.ClubDomicile = _match.ClubExterieur = null; _match.Participations = []; _match.Evenements = []; _match.Videos = [];

        var r = await Services.Matchs.EnregistrerAsync(_match, Services.Moi!);
        if (!r.Ok) { Erreur.Text = r.Erreur; return; }
        MatchEnregistre = r.Valeur;
        DialogResult = true;
    }
}
