using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using FootTalent.Infrastructure;
using FootTalent.Models;
using FootTalent.UI;

namespace FootTalent.Views;

public partial class LoginView : UserControl
{
    private List<AppUser> _users = new();

    /// <summary>Déclenché quand l'utilisateur clique sur un compte.</summary>
    public event Action<AppUser>? LoggedIn;

    public LoginView()
    {
        InitializeComponent();
        BuildFeatures();
        Loaded += async (_, _) => await LoadAccountsAsync();
    }

    private void BuildFeatures()
    {
        string[] features =
        {
            "Score calculé sur les 5 derniers matchs",
            "Favoris et notes privées par recruteur",
            "Demandes de contact validées par le joueur"
        };

        foreach (var text in features)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
            var badge = new Border
            {
                Width = 24, Height = 24, CornerRadius = new CornerRadius(12), Background = UiKit.Hex("#1FC47F"),
                Child = UiKit.Icon("IconCheck", 13, UiKit.Hex("#06281B"))
            };
            badge.Child.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            row.Children.Add(badge);
            row.Children.Add(new TextBlock
            {
                Text = text, Foreground = UiKit.Hex("#D6EBDF"), FontSize = 14,
                Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center
            });
            FeatureList.Children.Add(row);
        }
    }

    private async Task LoadAccountsAsync()
    {
        _users = await AppServices.ListUsersAsync();
        AccountList.ItemsSource = _users.Select(u =>
        {
            var (fore, back) = UiKit.RoleColors(u.Role);
            return new AccountRow
            {
                Id = u.Id,
                Name = u.DisplayName,
                Email = u.Email,
                Initials = UiKit.Initials(u.DisplayName),
                AvatarBrush = UiKit.Hex(UiKit.RoleAvatarColor(u.Role)),
                Role = u.Role,
                RoleFore = fore,
                RoleBack = back
            };
        }).ToList();
    }

    private void Account_Click(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is not AccountRow row) return;
        var user = _users.FirstOrDefault(u => u.Id == row.Id);
        if (user != null) LoggedIn?.Invoke(user);
    }
}
