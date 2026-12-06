using System.Windows;
using FootTalent.Infrastructure;
using FootTalent.UI;

namespace FootTalent.Views;

public partial class ContactsView : PageBase
{
    public ContactsView() => InitializeComponent();

    public override string PageTitle => "Mes demandes de contact";

    public override async Task LoadAsync()
    {
        var items = await AppServices.Contacts.ListForRecruiterAsync(Me.Id);
        var rows = items.Select(c =>
        {
            var name = c.Player?.Name ?? "Joueur";
            var (fill, initials) = UiKit.Avatar(name, c.Player?.PhotoUrl, c.Player?.Position ?? "");
            var (fore, back) = UiKit.StatusColors(c.Status);
            return new ContactRow
            {
                Id = c.Id,
                PlayerId = c.PlayerId,
                Name = name,
                Initials = initials,
                AvatarBrush = fill,
                DateText = c.CreatedAt.ToLocalTime().ToString("dd/MM/yyyy"),
                Message = c.Message,
                Status = c.Status,
                StatusFore = fore,
                StatusBack = back
            };
        }).ToList();

        ContactGrid.ItemsSource = rows;
        CountText.Text = rows.Count == 0 ? "Aucune demande envoyée" : rows.Count + " demande(s) envoyée(s)";
        TableCard.Visibility = rows.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        EmptyHost.Content = rows.Count == 0
            ? UiKit.EmptyState("IconMail", "Aucune demande", "Vous n'avez envoyé aucune demande de contact.")
            : null;
    }

    private async void Open_Click(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is ContactRow row && Nav != null)
            await Nav.OpenAsync(new FicheView(row.PlayerId));
    }
}
