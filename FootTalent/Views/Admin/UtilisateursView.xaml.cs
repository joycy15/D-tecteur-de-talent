using System.Windows;
using FootTalent.Infrastructure;
using FootTalent.Models;
using FootTalent.UI;

namespace FootTalent.Views;

/// <summary>Espace admin : activer / désactiver un compte, valider un recruteur.</summary>
public partial class UtilisateursView : PageBase
{
    public UtilisateursView() => InitializeComponent();

    public override string PageTitle => "Utilisateurs";

    public class UserRow
    {
        public int Id { get; init; }
        public string Name { get; init; } = "";
        public string Email { get; init; } = "";
        public string Role { get; init; } = "";
        public string Status { get; init; } = "";
        public string ToggleText { get; init; } = "";
        public Visibility ValidateVisibility { get; init; }
    }

    public override async Task LoadAsync()
    {
        var users = await AppServices.Auth.ListUsersAsync();
        UserGrid.ItemsSource = users.Select(u => new UserRow
        {
            Id = u.Id,
            Name = u.DisplayName,
            Email = u.Email,
            Role = u.Role,
            Status = !u.IsActive ? "Désactivé"
                   : u.Role == AppRoles.Recruteur && !u.IsValidated ? "À valider"
                   : "Actif",
            ToggleText = u.IsActive ? "Désactiver" : "Réactiver",
            ValidateVisibility = u.Role == AppRoles.Recruteur && !u.IsValidated && u.IsActive ? Visibility.Visible : Visibility.Collapsed
        }).ToList();
        CountText.Text = users.Count + " compte(s) · " + users.Count(u => !u.IsActive) + " désactivé(s)";
    }

    private async void Toggle_Click(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is not UserRow row) return;
        var activate = row.Status == "Désactivé";
        var (ok, message) = await AppServices.Auth.SetActiveAsync(Me.Id, row.Id, activate);
        await LoadAsync();
        UiKit.Say(Feedback, message, ok);
    }

    private async void Validate_Click(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is not UserRow row) return;
        var ok = await AppServices.Auth.ValidateRecruiterAsync(Me.Id, row.Id);
        await LoadAsync();
        UiKit.Say(Feedback, ok ? row.Name + " est validé." : "Validation impossible.", ok);
    }
}
