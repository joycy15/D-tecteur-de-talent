using System.Windows;
using FootTalent.Infrastructure;
using FootTalent.Models;
using FootTalent.UI;

namespace FootTalent.Views;

public partial class NiveauView : EspacePageBase
{
    public NiveauView() => InitializeComponent();

    public override string PageTitle => "Mon niveau";

    protected override void OnNoProfile()
    {
        Body.Visibility = Visibility.Collapsed;
        EmptyHost.Content = UiKit.EmptyState("IconPerson", "Profil introuvable",
            "Ton profil joueur n'a pas encore été créé. Demande à un recruteur de t'enregistrer.");
    }

    protected override async Task OnFicheLoadedAsync(PlayerFiche fiche)
    {
        var level = await AppServices.Players.GetLevelAsync(fiche.Player.Id);
        if (level?.Rank == null || level.PlayerScore == null || level.GroupAverage == null)
        {
            Body.Visibility = Visibility.Collapsed;
            EmptyHost.Content = UiKit.EmptyState("IconTrophy", "Pas encore de classement",
                "Ton rang apparaîtra dès qu'au moins un match sera enregistré.");
            return;
        }

        Body.Visibility = Visibility.Visible;
        EmptyHost.Content = null;

        var mine = level.PlayerScore.Value;
        var avg = level.GroupAverage.Value;
        var diff = Math.Round(mine - avg, 1);

        RankText.Text = LevelInfo.Ordinal(level.Rank.Value);
        SentenceText.Text = level.RankSentence;
        DiffText.Text = (diff >= 0 ? "+" : "") + diff.ToString("0.#") + " point(s) " + (diff >= 0 ? "au-dessus" : "en dessous") + " de la moyenne";
        DiffText.Foreground = UiKit.Hex(diff >= 0 ? "#12805C" : "#C8362D");

        MyBar.Content = UiKit.Bar(mine, UiKit.ScoreBrush(mine), 12);
        AvgBar.Content = UiKit.Bar(avg, UiKit.Hex("#98A2B3"), 12);
        MyValue.Text = mine.ToString("0.#");
        AvgValue.Text = avg.ToString("0.#");

        ExplainText.Text = $"Le groupe = les joueurs du même poste ({level.Position}) et de la même tranche d'âge, qui ont au moins un match enregistré ({level.GroupSize} joueur(s)).";
    }
}
