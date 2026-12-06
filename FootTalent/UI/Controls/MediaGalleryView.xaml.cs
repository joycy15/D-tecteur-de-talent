using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using FootTalent.Models;

namespace FootTalent.UI;

/// <summary>Galerie : miniatures des photos, vignettes cliquables pour les vidéos et liens YouTube.</summary>
public partial class MediaGalleryView : UserControl
{
    public MediaGalleryView() => InitializeComponent();

    public void Set(IList<MediaItem> items)
    {
        Host.Children.Clear();
        EmptyText.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        foreach (var m in items)
            Host.Children.Add(BuildTile(m));
    }

    private static Button BuildTile(MediaItem m)
    {
        var isPhoto = m.Kind == "Photo";
        var title = string.IsNullOrWhiteSpace(m.Title)
            ? (m.Kind == "YouTube" ? "Lien YouTube" : m.Kind == "Video" ? "Vidéo" : "Photo")
            : m.Title;

        // Miniature
        var thumb = new Grid { Height = 92 };
        var thumbBorder = new Border { CornerRadius = new CornerRadius(11, 11, 0, 0) };
        var image = isPhoto ? UiKit.LoadImage(m.Url, 320) : null;
        if (image != null)
        {
            thumbBorder.Background = new ImageBrush(image) { Stretch = Stretch.UniformToFill };
        }
        else
        {
            var bg = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
            bg.GradientStops.Add(new GradientStop(Color.FromRgb(0x0F, 0x3B, 0x2B), 0));
            bg.GradientStops.Add(new GradientStop(Color.FromRgb(0x13, 0x53, 0x3C), 1));
            thumbBorder.Background = bg;
        }
        thumb.Children.Add(thumbBorder);

        if (!isPhoto)
        {
            var play = new Border
            {
                Width = 38, Height = 38, CornerRadius = new CornerRadius(19), Background = UiKit.Hex("#E6FFFFFF"),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                Child = UiKit.Icon("IconPlay", 18, UiKit.Primary)
            };
            play.Child.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            thumb.Children.Add(play);
        }

        var stack = new StackPanel();
        stack.Children.Add(thumb);
        stack.Children.Add(new TextBlock
        {
            Text = title, FontSize = 12, FontWeight = FontWeights.SemiBold, Margin = new Thickness(10, 8, 10, 9),
            TextTrimming = TextTrimming.CharacterEllipsis
        });

        var url = m.Url;
        var tile = new Button
        {
            Style = UiKit.Resource("CardButton"),
            Padding = new Thickness(0),
            Width = 150,
            Margin = new Thickness(0, 0, 12, 12),
            ToolTip = "Ouvrir",
            Content = stack
        };
        tile.Click += (_, _) => UiKit.OpenExternal(url);
        return tile;
    }
}
