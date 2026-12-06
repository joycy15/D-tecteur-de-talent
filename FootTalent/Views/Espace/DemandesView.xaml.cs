using System.Windows;
using FootTalent.Infrastructure;
using FootTalent.Models;
using FootTalent.UI;

namespace FootTalent.Views;

public partial class DemandesView : EspacePageBase
{
    private int _playerId;

    public DemandesView() => InitializeComponent();

    public override string PageTitle => "Demandes de contact";

    protected override void OnNoProfile()
    {
        Body.Visibility = Visibility.Collapsed;
        EmptyHost.Content = UiKit.EmptyState("IconPerson", "Profil introuvable",
            "Ton profil joueur n'a pas encore été créé. Demande à un recruteur de t'enregistrer.");
    }

    protected override async Task OnFicheLoadedAsync(PlayerFiche fiche)
    {
        _playerId = fiche.Player.Id;
        await RefreshAsync();
    }

    private async Task RefreshAsync()
    {
        var requests = await AppServices.Contacts.ListForPlayerAsync(_playerId);
        var rows = requests.Select(r =>
        {
            var name = r.Recruiter?.DisplayName ?? "Recruteur";
            var (fore, back) = UiKit.StatusColors(r.Status);
            return new ContactRow
            {
                Id = r.Id,
                Name = name,
                Initials = UiKit.Initials(name),
                AvatarBrush = UiKit.Hex(UiKit.RoleAvatarColor(AppRoles.Recruteur)),
                DateText = r.CreatedAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm"),
                Message = r.Message,
                MessageVisibility = string.IsNullOrWhiteSpace(r.Message) ? Visibility.Collapsed : Visibility.Visible,
                Status = r.Status,
                StatusFore = fore,
                StatusBack = back,
                ActionsVisibility = r.Status == ContactStatus.Pending ? Visibility.Visible : Visibility.Collapsed
            };
        }).ToList();

        RequestList.ItemsSource = rows;
        Body.Visibility = rows.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        EmptyHost.Content = rows.Count == 0
            ? UiKit.EmptyState("IconMail", "Aucune demande pour le moment", "Les demandes des recruteurs apparaîtront ici.")
            : null;
    }

    private async Task RespondAsync(object sender, bool accept)
    {
        if (((FrameworkElement)sender).DataContext is not ContactRow row) return;
        await AppServices.Contacts.RespondAsync(row.Id, _playerId, accept);
        await RefreshAsync();
    }

    private async void Accept_Click(object sender, RoutedEventArgs e) => await RespondAsync(sender, true);

    private async void Refuse_Click(object sender, RoutedEventArgs e) => await RespondAsync(sender, false);
}
