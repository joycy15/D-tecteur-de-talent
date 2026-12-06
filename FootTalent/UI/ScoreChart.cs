using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using FootTalent.Models;

namespace FootTalent.UI;

/// <summary>Courbe du score match après match, dessinée en C# (aucune bibliothèque).</summary>
public class ScoreChart : Canvas
{
    private List<ScorePoint> _points = new();

    public void SetPoints(IEnumerable<ScorePoint> points)
    {
        _points = points.ToList();
        Redraw();
    }

    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);
        Redraw();
    }

    private void Redraw()
    {
        Children.Clear();
        double w = ActualWidth, h = ActualHeight;
        if (w < 120 || h < 100) return;

        if (_points.Count == 0)
        {
            var empty = new TextBlock
            {
                Text = "Pas encore de matchs : la courbe apparaîtra après le premier match.",
                Foreground = UiKit.Muted, FontSize = 13
            };
            Canvas.SetLeft(empty, 8);
            Canvas.SetTop(empty, h / 2 - 10);
            Children.Add(empty);
            return;
        }

        const double left = 44, right = 18, top = 22, bottom = 34;

        double minScore = _points.Min(p => p.Score), maxScore = _points.Max(p => p.Score);
        double yMin = Math.Max(0, Math.Floor((minScore - 5) / 10) * 10);
        double yMax = Math.Min(100, Math.Ceiling((maxScore + 5) / 10) * 10);
        if (yMax - yMin < 20) yMax = Math.Min(100, yMin + 20);
        if (yMax - yMin < 20) yMin = Math.Max(0, yMax - 20);

        double X(int i) => _points.Count == 1
            ? (left + (w - right)) / 2
            : left + i * ((w - left - right) / (_points.Count - 1));
        double Y(double v) => top + (h - top - bottom) * (1 - (v - yMin) / (yMax - yMin));

        // Grille horizontale + repères de l'axe
        for (double g = yMin; g <= yMax + 0.001; g += 10)
        {
            var line = new Line
            {
                X1 = left, X2 = w - right, Y1 = Y(g), Y2 = Y(g),
                Stroke = UiKit.Hex("#E3EAE6"), StrokeThickness = 1
            };
            Children.Add(line);

            var label = new TextBlock { Text = g.ToString("0"), FontSize = 11, Foreground = UiKit.Muted, Width = 32, TextAlignment = TextAlignment.Right };
            Canvas.SetLeft(label, 4);
            Canvas.SetTop(label, Y(g) - 8);
            Children.Add(label);
        }

        var pts = new PointCollection();
        for (int i = 0; i < _points.Count; i++) pts.Add(new Point(X(i), Y(_points[i].Score)));

        // Zone dégradée sous la courbe
        if (_points.Count > 1)
        {
            var area = new PointCollection { new Point(X(0), Y(yMin)) };
            foreach (var p in pts) area.Add(p);
            area.Add(new Point(X(_points.Count - 1), Y(yMin)));

            var fill = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0), EndPoint = new Point(0, 1)
            };
            fill.GradientStops.Add(new GradientStop(Color.FromArgb(70, 0x12, 0x80, 0x5C), 0));
            fill.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0x12, 0x80, 0x5C), 1));
            Children.Add(new Polygon { Points = area, Fill = fill });

            Children.Add(new Polyline
            {
                Points = pts, Stroke = UiKit.Primary, StrokeThickness = 3,
                StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
            });
        }

        // Points + numéros de match (infobulle au survol)
        for (int i = 0; i < _points.Count; i++)
        {
            var p = _points[i];
            var dot = new Ellipse
            {
                Width = 12, Height = 12, Fill = Brushes.White, Stroke = UiKit.Primary, StrokeThickness = 3,
                ToolTip = $"Match {p.MatchNumber} · {p.Date:dd/MM/yyyy}\nvs {p.Opponent}\nNote : {p.Rating:0.#} / 10\nScore : {p.Score:0.#}"
            };
            Canvas.SetLeft(dot, X(i) - 6);
            Canvas.SetTop(dot, Y(p.Score) - 6);
            Children.Add(dot);

            var tick = new TextBlock { Text = "M" + p.MatchNumber, FontSize = 11, Foreground = UiKit.Muted, Width = 36, TextAlignment = TextAlignment.Center };
            Canvas.SetLeft(tick, X(i) - 18);
            Canvas.SetTop(tick, h - bottom + 10);
            Children.Add(tick);
        }

        // Valeur du dernier point
        var last = _points[^1];
        var value = new TextBlock
        {
            Text = last.Score.ToString("0.#"), FontSize = 12.5, FontWeight = FontWeights.Bold,
            Foreground = UiKit.Primary, Width = 44, TextAlignment = TextAlignment.Center
        };
        Canvas.SetLeft(value, X(_points.Count - 1) - 22);
        Canvas.SetTop(value, Y(last.Score) - 28);
        Children.Add(value);
    }
}
