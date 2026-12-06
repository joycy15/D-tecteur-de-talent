using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using FootTalent.Infrastructure;
using FootTalent.Services;
using FootTalent.UI;

namespace FootTalent.Views;

/// <summary>Fiche complète d'un joueur : score, courbe, matchs, médias ; favoris, note privée et contact pour les recruteurs.</summary>
public partial class FicheView : PageBase
{
    private readonly int _playerId;
    private bool _isFavorite;
    private Button? _favoriteButton;

    public FicheView(int playerId)
    {
        InitializeComponent();
        _playerId = playerId;
        UiKit.ForwardWheel(MatchesGrid);
    }

    public override string PageTitle => "Fiche joueur";

    public override async Task LoadAsync()
    {
        var me = Me;
        var fiche = await AppServices.Players.GetFicheAsync(_playerId);

        // Un joueur ne voit que sa propre fiche
        if (fiche == null || !PlayerService.CanView(fiche.Player, me))
        {
            MainScroll.Visibility = Visibility.Collapsed;
            DeniedHost.Content = UiKit.EmptyState("IconWarning", "Fiche introuvable ou accès refusé",
                "Cette fiche n'existe pas, ou vous n'avez pas le droit de la consulter.");
            return;
        }

        MainScroll.Visibility = Visibility.Visible;
        DeniedHost.Content = null;

        // En-tête + boutons d'action
        Header.Set(fiche.Player);
        Header.Actions.Children.Clear();

        if (PlayerService.CanEdit(fiche.Player, me))
        {
            var edit = new Button { Content = IconLabel("IconEdit", "Modifier la fiche") };
            edit.Click += async (_, _) =>
            {
                if (Nav != null) await Nav.OpenAsync(new EditionView(_playerId));
            };
            Header.Actions.Children.Add(edit);
        }

        if (me.IsRecruiter)
        {
            _favoriteButton = new Button { Margin = new Thickness(10, 0, 0, 0) };
            _favoriteButton.Click += async (_, _) =>
            {
                _isFavorite = await AppServices.Favorites.ToggleAsync(me.Id, _playerId);
                UpdateFavoriteButton();
            };
            Header.Actions.Children.Add(_favoriteButton);

            _isFavorite = await AppServices.Favorites.IsFavoriteAsync(me.Id, _playerId);
            UpdateFavoriteButton();

            NoteBox.Text = (await AppServices.Notes.GetAsync(me.Id, _playerId))?.Text ?? "";
            NoteFeedback.Visibility = Visibility.Collapsed;
            ContactFeedback.Visibility = Visibility.Collapsed;
            RecruiterPanel.Visibility = Visibility.Visible;
        }
        else
        {
            RecruiterPanel.Visibility = Visibility.Collapsed;
        }

        // Score + tendance
        ScoreText.Text = UiKit.Num(fiche.Score);
        ScoreText.Foreground = UiKit.ScoreBrush(fiche.Score);
        Gauge.HasValue = fiche.Score != null;
        Gauge.Value = fiche.Score ?? 0;
        TrendHost.Content = UiKit.TrendChip(fiche.Trend);

        // Chiffres clés
        var stats = fiche.Stats;
        KpiGrid.Children.Clear();
        KpiGrid.Children.Add(Spaced(UiKit.KpiTile("Matchs", stats.Count.ToString(), stats.Sum(s => s.Minutes) + " minutes"), 0, 0, 10, 10));
        KpiGrid.Children.Add(Spaced(UiKit.KpiTile("Buts", stats.Sum(s => s.Goals).ToString()), 10, 0, 0, 10));
        KpiGrid.Children.Add(Spaced(UiKit.KpiTile("Passes décisives", stats.Sum(s => s.Assists).ToString()), 0, 10, 10, 0));
        KpiGrid.Children.Add(Spaced(UiKit.KpiTile("Note moyenne", stats.Count == 0 ? "—" : stats.Average(s => s.Rating).ToString("0.0"), "sur 10"), 10, 10, 0, 0));

        Chart.SetPoints(fiche.History);

        // Matchs (du plus récent au plus ancien)
        var rows = fiche.Stats.AsEnumerable().Reverse().Select(MatchRow.From).ToList();
        MatchesGrid.ItemsSource = rows;
        MatchesGrid.Visibility = rows.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        NoMatchText.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        Details.Set(fiche.Player);
        Gallery.Set(fiche.Media);
    }

    private static FrameworkElement Spaced(FrameworkElement element, double left, double top, double right, double bottom)
    {
        element.Margin = new Thickness(left, top, right, bottom);
        return element;
    }

    private static StackPanel IconLabel(string iconKey, string text)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        var icon = UiKit.Icon(iconKey, 15, UiKit.Hex("#10231A"));
        icon.Width = 15;
        panel.Children.Add(icon);
        panel.Children.Add(new TextBlock { Text = text, Margin = new Thickness(8, 0, 0, 0) });
        return panel;
    }

    private void UpdateFavoriteButton()
    {
        if (_favoriteButton == null) return;

        var gold = UiKit.Hex("#9A6700");
        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        panel.Children.Add(UiKit.Icon("IconStar", 15, _isFavorite ? UiKit.Hex("#E8A400") : UiKit.Hex("#98A2B3")));
        panel.Children.Add(new TextBlock
        {
            Text = _isFavorite ? "Dans mes favoris" : "Ajouter aux favoris",
            Margin = new Thickness(8, 0, 0, 0),
            Foreground = _isFavorite ? gold : UiKit.Hex("#10231A")
        });
        _favoriteButton.Content = panel;

        if (_isFavorite)
        {
            _favoriteButton.Background = UiKit.Hex("#FFF4D6");
            _favoriteButton.BorderBrush = UiKit.Hex("#F2D98B");
        }
        else
        {
            _favoriteButton.ClearValue(Control.BackgroundProperty);
            _favoriteButton.ClearValue(Control.BorderBrushProperty);
        }
    }

    private async void SaveNote_Click(object sender, RoutedEventArgs e)
    {
        await AppServices.Notes.SaveAsync(Me.Id, _playerId, NoteBox.Text);
        UiKit.Say(NoteFeedback, "Note enregistrée", true);
    }

    private async void Contact_Click(object sender, RoutedEventArgs e)
    {
        var (ok, message) = await AppServices.Contacts.RequestAsync(Me.Id, _playerId, ContactBox.Text);
        UiKit.Say(ContactFeedback, message, ok);
        if (ok) ContactBox.Clear();
    }
}
