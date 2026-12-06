using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using FootTalent.Infrastructure;
using FootTalent.Models;
using FootTalent.UI;

namespace FootTalent.Views;

/// <summary>Liste des joueurs (recruteur / admin) : recherche, filtres, tri, vue cartes ou tableau.</summary>
public partial class ListeView : PageBase
{
    private List<PlayerSummary> _all = new();
    private readonly bool _ready;

    public ListeView()
    {
        InitializeComponent();

        PositionCombo.ItemsSource = new[] { "Tous les postes" }.Concat(Positions.All).ToList();
        TrendCombo.ItemsSource = new[] { "Toutes les tendances", "En hausse", "En baisse" };
        SortCombo.ItemsSource = new[] { "Tri : meilleur score", "Tri : nom (A–Z)", "Tri : âge", "Tri : matchs joués" };
        PositionCombo.SelectedIndex = 0;
        TrendCombo.SelectedIndex = 0;
        SortCombo.SelectedIndex = 0;

        _ready = true;
    }

    public override string PageTitle => "Joueurs";

    public override async Task LoadAsync()
    {
        NewButton.Visibility = Me.IsRecruiter ? Visibility.Visible : Visibility.Collapsed;
        _all = await AppServices.Players.ListSummariesAsync();
        Apply();
    }

    private static bool Matches(string? text, string search) =>
        text != null &&
        CultureInfo.CurrentCulture.CompareInfo.IndexOf(text, search,
            CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;

    private void Apply()
    {
        if (!_ready) return;

        IEnumerable<PlayerSummary> query = _all;

        var search = SearchBox.Text.Trim();
        if (search.Length > 0)
            query = query.Where(s => Matches(s.Player.Name, search) || Matches(s.Player.Club, search) || Matches(s.Player.City, search));

        if (PositionCombo.SelectedIndex > 0)
        {
            var position = Positions.All[PositionCombo.SelectedIndex - 1];
            query = query.Where(s => s.Player.Position == position);
        }

        if (TrendCombo.SelectedIndex == 1) query = query.Where(s => s.Trend == Trend.Up);
        else if (TrendCombo.SelectedIndex == 2) query = query.Where(s => s.Trend == Trend.Down);

        IEnumerable<PlayerSummary> sorted = SortCombo.SelectedIndex switch
        {
            1 => query.OrderBy(s => s.Player.Name),
            2 => query.OrderBy(s => s.Player.Age).ThenBy(s => s.Player.Name),
            3 => query.OrderByDescending(s => s.MatchCount).ThenBy(s => s.Player.Name),
            _ => query.OrderByDescending(s => s.Score ?? -1).ThenBy(s => s.Player.Name)
        };

        var rows = sorted.Select(PlayerRow.From).ToList();
        CardsList.ItemsSource = rows;
        PlayersGrid.ItemsSource = rows;

        CountText.Text = rows.Count == _all.Count
            ? $"{_all.Count} joueur(s) enregistré(s)"
            : $"{rows.Count} résultat(s) sur {_all.Count} joueur(s)";

        EmptyHost.Content = rows.Count == 0
            ? UiKit.EmptyState("IconSearch", "Aucun joueur trouvé", "Modifiez la recherche ou les filtres pour élargir les résultats.")
            : null;

        ApplyView();
    }

    private void ApplyView()
    {
        var table = TableToggle.IsChecked == true;
        CardsScroll.Visibility = table ? Visibility.Collapsed : Visibility.Visible;
        TableCard.Visibility = table ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Filter_Changed(object sender, RoutedEventArgs e) => Apply();

    private void View_Changed(object sender, RoutedEventArgs e)
    {
        if (_ready) ApplyView();
    }

    private async void New_Click(object sender, RoutedEventArgs e)
    {
        if (Nav != null) await Nav.OpenAsync(new EditionView(null));
    }

    private async void Open_Click(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is PlayerRow row && Nav != null)
            await Nav.OpenAsync(new FicheView(row.Id));
    }

    private async void Grid_DoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (PlayersGrid.SelectedItem is PlayerRow row && Nav != null)
            await Nav.OpenAsync(new FicheView(row.Id));
    }
}
