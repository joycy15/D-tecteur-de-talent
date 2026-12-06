using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using FootTalent.Infrastructure;
using FootTalent.Models;
using FootTalent.Services;
using FootTalent.UI;
using FootTalent.Views;

namespace FootTalent;

public partial class MainWindow : Window, INavigator
{
    private readonly Stack<PageBase> _history = new();
    private PageBase? _current;

    public MainWindow()
    {
        InitializeComponent();
        LoginScreen.LoggedIn += OnLoggedIn;

        // Si un administrateur désactive le compte pendant la session, l'utilisateur est déconnecté avec un message.
        _sessionTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
        _sessionTimer.Tick += async (_, _) =>
        {
            if (AppServices.User is not { } me) return;
            if (!await AppServices.Auth.IsStillActiveAsync(me.Id)) SignOutToLogin(AuthService.DisabledMessage);
        };
        _sessionTimer.Start();
    }

    private readonly System.Windows.Threading.DispatcherTimer _sessionTimer;

    // ---------- Connexion / déconnexion ----------
    private void OnLoggedIn(AppUser user)
    {
        AppServices.SignIn(user);
        BuildShell(user);

        LoginScreen.Visibility = Visibility.Collapsed;
        ShellScreen.Visibility = Visibility.Visible;
        TopDate.Text = UiKit.FrenchDate(DateTime.Now);

        // Le premier élément du menu est coché → son écran s'ouvre.
        if (NavPanel.Children.OfType<RadioButton>().FirstOrDefault() is { } first) first.IsChecked = true;
    }

    private void Logout_Click(object sender, RoutedEventArgs e) => SignOutToLogin(null);

    private void SignOutToLogin(string? notice)
    {
        AppServices.SignOut();
        _history.Clear();
        _current = null;
        PageHost.Content = null;
        NavPanel.Children.Clear();

        ShellScreen.Visibility = Visibility.Collapsed;
        LoginScreen.Visibility = Visibility.Visible;
        LoginScreen.Reset(notice);
    }

    // ---------- Menu selon le rôle ----------
    private void BuildShell(AppUser user)
    {
        var me = AppServices.User!;
        NavPanel.Children.Clear();

        UserAvatar.Fill = UiKit.Hex(UiKit.RoleAvatarColor(user.Role));
        UserInitials.Text = UiKit.Initials(user.DisplayName);
        UserName.Text = user.DisplayName;
        UserRole.Text = user.Role;

        NewPlayerButton.Visibility = me.IsRecruiter ? Visibility.Visible : Visibility.Collapsed;

        if (me.IsPlayer)
        {
            NavTitle.Text = "MON ESPACE";
            AddNav("Mon profil", "IconPerson", () => new ProfilView());
            AddNav("Mes stats", "IconStats", () => new StatsView());
            AddNav("Mon évolution", "IconTrend", () => new EvolutionView());
            AddNav("Mon niveau", "IconTrophy", () => new NiveauView());
            AddNav("Mes conseils", "IconBulb", () => new ConseilsView());
            AddNav("Demandes de contact", "IconMail", () => new DemandesView());
        }
        else
        {
            NavTitle.Text = "SCOUTING";
            AddNav("Joueurs", "IconGroup", () => new ListeView());
            if (me.IsAdmin) AddNav("Utilisateurs", "IconPerson", () => new UtilisateursView());
            if (me.IsRecruiter)
            {
                AddNav("Favoris", "IconStar", () => new FavorisView());
                AddNav("Mes demandes", "IconMail", () => new ContactsView());
            }
        }
    }

    private void AddNav(string label, string iconKey, Func<PageBase> create)
    {
        var item = new RadioButton
        {
            Style = UiKit.Resource("NavItem"),
            Content = label,
            Tag = (Geometry)FindResource(iconKey),
            GroupName = "nav"
        };
        item.Checked += async (_, _) =>
        {
            _history.Clear();
            await ShowAsync(create());
        };
        NavPanel.Children.Add(item);
    }

    private async void NewPlayer_Click(object sender, RoutedEventArgs e)
        => await OpenAsync(new EditionView(null));

    // ---------- Navigation ----------
    private async Task ShowAsync(PageBase page)
    {
        page.Nav = this;
        _current = page;
        PageHost.Content = page;
        TopTitle.Text = page.PageTitle;
        BackButton.Visibility = _history.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        try
        {
            await page.LoadAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show("Impossible de charger cet écran :\n\n" + ex.Message, "FootTalent",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    public Task OpenAsync(PageBase page, bool replaceCurrent = false)
    {
        if (_current != null && !replaceCurrent) _history.Push(_current);
        return ShowAsync(page);
    }

    public async Task BackAsync()
    {
        if (_history.Count == 0) return;
        await ShowAsync(_history.Pop());
    }

    private async void Back_Click(object sender, RoutedEventArgs e) => await BackAsync();
}
