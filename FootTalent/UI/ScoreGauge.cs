using System.Windows;
using System.Windows.Media;

namespace FootTalent.UI;

/// <summary>Anneau de score (0–100). Le chiffre au centre est un TextBlock posé par-dessus dans le XAML.</summary>
public class ScoreGauge : FrameworkElement
{
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(double), typeof(ScoreGauge),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty HasValueProperty = DependencyProperty.Register(
        nameof(HasValue), typeof(bool), typeof(ScoreGauge),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public double Value
    {
        get => (double)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    /// <summary>false → anneau gris vide (pas encore de score).</summary>
    public bool HasValue
    {
        get => (bool)GetValue(HasValueProperty);
        set => SetValue(HasValueProperty, value);
    }

    protected override void OnRender(DrawingContext dc)
    {
        const double thickness = 12;
        double size = Math.Min(ActualWidth, ActualHeight);
        double r = size / 2 - thickness / 2 - 1;
        if (r <= 0) return;

        var center = new Point(ActualWidth / 2, ActualHeight / 2);
        dc.DrawEllipse(null, new Pen(UiKit.Hex("#E7EDE9"), thickness), center, r, r);

        double v = Math.Clamp(Value, 0, 100);
        if (!HasValue || v <= 0) return;

        double angle = Math.Min(v / 100 * 360, 359.9);
        double rad = (angle - 90) * Math.PI / 180;
        var start = new Point(center.X, center.Y - r);
        var end = new Point(center.X + r * Math.Cos(rad), center.Y + r * Math.Sin(rad));

        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            ctx.BeginFigure(start, false, false);
            ctx.ArcTo(end, new Size(r, r), 0, angle > 180, SweepDirection.Clockwise, true, false);
        }
        geometry.Freeze();

        var pen = new Pen(UiKit.ScoreBrush(v), thickness)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round
        };
        dc.DrawGeometry(null, pen, geometry);
    }
}
