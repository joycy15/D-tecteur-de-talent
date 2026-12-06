using System.Windows;
using System.Windows.Controls;
using FootTalent.Models;

namespace FootTalent.UI;

/// <summary>Liste « libellé : valeur » des informations d'un joueur.</summary>
public partial class PlayerDetailsCard : UserControl
{
    public PlayerDetailsCard() => InitializeComponent();

    public void Set(Player p)
    {
        RowsPanel.Children.Clear();
        AddRow("Âge", p.Age + " ans");
        AddRow("Poste", p.Position);
        AddRow("Pied fort", p.PreferredFoot);
        AddRow("Ville", string.IsNullOrWhiteSpace(p.City) ? "—" : p.City);
        AddRow("Club", string.IsNullOrWhiteSpace(p.Club) ? "—" : p.Club);
    }

    private void AddRow(string label, string value)
    {
        var row = new Grid { Margin = new Thickness(0, 0, 0, 11) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.Children.Add(new TextBlock { Text = label, Style = UiKit.Resource("Muted") });

        var val = new TextBlock { Text = value, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
        Grid.SetColumn(val, 1);
        row.Children.Add(val);
        RowsPanel.Children.Add(row);
    }
}
