using System.Windows;
using System.Windows.Controls;
using FootTalent.Models;

namespace FootTalent.UI;

/// <summary>En-tête d'une fiche joueur : photo, nom, badge vérifié, puces et boutons d'action.</summary>
public partial class PlayerHeaderCard : UserControl
{
    public PlayerHeaderCard() => InitializeComponent();

    /// <summary>Les écrans y ajoutent leurs boutons (favoris, modifier…).</summary>
    public StackPanel Actions => ActionsPanel;

    public void Set(Player p)
    {
        var (fill, initials) = UiKit.Avatar(p.Name, p.PhotoUrl, p.Position);
        AvatarEllipse.Fill = fill;
        AvatarInitials.Text = initials;
        NameText.Text = p.Name;
        VerifiedBadge.Visibility = p.IsVerified ? Visibility.Visible : Visibility.Collapsed;

        ChipsPanel.Children.Clear();
        var (pf, pb) = UiKit.PositionColors(p.Position);
        var neutralFore = UiKit.Hex("#475467");
        var neutralBack = UiKit.Hex("#EEF1F4");
        AddChip(UiKit.Chip(p.Position, pf, pb, 12.5));
        AddChip(UiKit.Chip(p.Age + " ans", neutralFore, neutralBack, 12.5));
        AddChip(UiKit.Chip("Pied " + p.PreferredFoot.ToLowerInvariant(), neutralFore, neutralBack, 12.5));

        var club = string.IsNullOrWhiteSpace(p.Club) ? "Club non renseigné" : p.Club;
        SubText.Text = string.IsNullOrWhiteSpace(p.City) ? club : club + " · " + p.City;
    }

    private void AddChip(FrameworkElement chip)
    {
        chip.Margin = new Thickness(0, 0, 8, 0);
        ChipsPanel.Children.Add(chip);
    }
}
