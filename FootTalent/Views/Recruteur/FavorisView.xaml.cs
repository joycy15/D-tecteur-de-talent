using System.Windows;
using FootTalent.Infrastructure;
using FootTalent.UI;

namespace FootTalent.Views;

public partial class FavorisView : PageBase
{
    public FavorisView() => InitializeComponent();

    public override string PageTitle => "Mes favoris";

    public override async Task LoadAsync()
    {
        var items = await AppServices.Favorites.ListAsync(Me.Id);
        var rows = items.Select(f =>
        {
            var p = f.Summary.Player;
            var (fill, initials) = UiKit.Avatar(p.Name, p.PhotoUrl, p.Position);
            var (pf, pb) = UiKit.PositionColors(p.Position);
            var (tt, tf, tb) = UiKit.TrendInfo(f.Summary.Trend);
            return new FavoriteRow
            {
                PlayerId = p.Id,
                Name = p.Name,
                Initials = initials,
                AvatarBrush = fill,
                Position = p.Position,
                PositionFore = pf,
                PositionBack = pb,
                AgeText = p.Age + " ans",
                ScoreText = UiKit.Num(f.Summary.Score),
                ScoreBrush = UiKit.ScoreBrush(f.Summary.Score),
                TrendText = tt,
                TrendFore = tf,
                TrendBack = tb,
                NoteText = f.NoteText,
                AddedText = "Ajouté le " + f.AddedAt.ToLocalTime().ToString("dd/MM/yyyy")
            };
        }).ToList();

        FavGrid.ItemsSource = rows;
        CountText.Text = rows.Count == 0 ? "Aucun joueur suivi" : rows.Count + " joueur(s) suivi(s)";
        TableCard.Visibility = rows.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        EmptyHost.Content = rows.Count == 0
            ? UiKit.EmptyState("IconStar", "Aucun favori", "Ouvrez une fiche joueur et cliquez sur « Ajouter aux favoris ».")
            : null;
    }

    private async void Open_Click(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is FavoriteRow row && Nav != null)
            await Nav.OpenAsync(new FicheView(row.PlayerId));
    }

    private async void Remove_Click(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is not FavoriteRow row) return;
        await AppServices.Favorites.ToggleAsync(Me.Id, row.PlayerId);   // déjà en favori → retiré
        await LoadAsync();
    }
}
