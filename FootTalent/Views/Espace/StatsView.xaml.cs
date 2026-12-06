using System.Windows;
using System.Windows.Controls;
using FootTalent.Models;
using FootTalent.UI;

namespace FootTalent.Views;

public partial class StatsView : EspacePageBase
{
    public StatsView()
    {
        InitializeComponent();
        UiKit.ForwardWheel(MatchesGrid);
    }

    public override string PageTitle => "Mes stats";

    protected override void OnNoProfile()
    {
        Body.Visibility = Visibility.Collapsed;
        EmptyHost.Content = UiKit.EmptyState("IconPerson", "Profil introuvable",
            "Ton profil joueur n'a pas encore été créé. Demande à un recruteur de t'enregistrer.");
    }

    protected override Task OnFicheLoadedAsync(PlayerFiche fiche)
    {
        var stats = fiche.Stats;
        if (stats.Count == 0)
        {
            Body.Visibility = Visibility.Collapsed;
            EmptyHost.Content = UiKit.EmptyState("IconStats", "Aucun match enregistré",
                "Tes statistiques apparaîtront dès que ton premier match sera enregistré.");
            return Task.CompletedTask;
        }

        Body.Visibility = Visibility.Visible;
        EmptyHost.Content = null;

        KpiGrid.Children.Clear();
        AddKpi(UiKit.KpiTile("Matchs", stats.Count.ToString()), 0);
        AddKpi(UiKit.KpiTile("Minutes", stats.Sum(s => s.Minutes).ToString()), 1);
        AddKpi(UiKit.KpiTile("Buts", stats.Sum(s => s.Goals).ToString()), 2);
        AddKpi(UiKit.KpiTile("Passes D.", stats.Sum(s => s.Assists).ToString()), 3);
        AddKpi(UiKit.KpiTile("Note moy.", stats.Average(s => s.Rating).ToString("0.0"), "sur 10"), 4);

        MatchesGrid.ItemsSource = stats.AsEnumerable().Reverse().Select(MatchRow.From).ToList();
        return Task.CompletedTask;
    }

    private void AddKpi(FrameworkElement tile, int index)
    {
        tile.Margin = new Thickness(index == 0 ? 0 : 6, 0, index == 4 ? 0 : 6, 0);
        KpiGrid.Children.Add(tile);
    }
}
