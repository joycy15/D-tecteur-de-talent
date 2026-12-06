using System.Windows;
using FootTalent.Models;
using FootTalent.UI;

namespace FootTalent.Views;

public partial class EvolutionView : EspacePageBase
{
    public EvolutionView()
    {
        InitializeComponent();
        UiKit.ForwardWheel(HistoryGrid);
    }

    public override string PageTitle => "Mon évolution";

    protected override void OnNoProfile()
    {
        Body.Visibility = Visibility.Collapsed;
        EmptyHost.Content = UiKit.EmptyState("IconPerson", "Profil introuvable",
            "Ton profil joueur n'a pas encore été créé. Demande à un recruteur de t'enregistrer.");
    }

    protected override Task OnFicheLoadedAsync(PlayerFiche fiche)
    {
        Body.Visibility = Visibility.Visible;
        EmptyHost.Content = null;

        ScoreText.Text = UiKit.Num(fiche.Score);
        ScoreText.Foreground = UiKit.ScoreBrush(fiche.Score);
        Gauge.HasValue = fiche.Score != null;
        Gauge.Value = fiche.Score ?? 0;
        TrendHost.Content = UiKit.TrendChip(fiche.Trend);
        Chart.SetPoints(fiche.History);

        var rows = new List<HistoryRow>();
        double? previous = null;
        foreach (var p in fiche.History)
        {
            string delta = "—";
            var deltaBrush = UiKit.Muted;
            if (previous != null)
            {
                var d = Math.Round(p.Score - previous.Value, 1);
                delta = (d > 0 ? "+" : "") + d.ToString("0.#");
                deltaBrush = d > 0 ? UiKit.Hex("#12805C") : d < 0 ? UiKit.Hex("#C8362D") : UiKit.Muted;
            }
            previous = p.Score;
            rows.Add(new HistoryRow
            {
                MatchText = "M" + p.MatchNumber,
                Opponent = p.Opponent,
                RatingText = p.Rating.ToString("0.#") + " / 10",
                ScoreText = p.Score.ToString("0.#"),
                ScoreBrush = UiKit.ScoreBrush(p.Score),
                DeltaText = delta,
                DeltaBrush = deltaBrush
            });
        }
        rows.Reverse();
        HistoryGrid.ItemsSource = rows;
        return Task.CompletedTask;
    }
}
