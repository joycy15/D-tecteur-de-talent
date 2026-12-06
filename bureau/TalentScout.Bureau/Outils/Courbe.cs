using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using TalentScout.Bureau.Core.Services;

namespace TalentScout.Bureau.Outils;

public sealed record Serie(string Nom, IReadOnlyList<PointCourbe> Points, Brush Couleur);

/// <summary>Graphique en ligne simple (dessiné à la main, sans bibliothèque) : axe des dates, grille, points.</summary>
public sealed class Courbe : Canvas
{
    private IReadOnlyList<Serie> _series = [];
    private double? _min, _max;
    private string _unite = "";

    public Courbe()
    {
        Height = 260;
        Background = Brushes.Transparent;
        ClipToBounds = true;
        SizeChanged += (_, _) => Dessiner();
    }

    public void Afficher(IReadOnlyList<Serie> series, double? min = null, double? max = null, string unite = "")
    {
        _series = series; _min = min; _max = max; _unite = unite;
        Dessiner();
    }

    private void Dessiner()
    {
        Children.Clear();
        var points = _series.SelectMany(s => s.Points).ToList();
        if (points.Count == 0 || ActualWidth < 50)
        {
            Children.Add(new TextBlock { Text = "Pas encore de données.", Foreground = Ui.Pinceau("GrisDiscret"), Margin = new Thickness(10) });
            return;
        }
        const double gauche = 46, droite = 16, haut = 26, bas = 30;
        double l = ActualWidth - gauche - droite, h = ActualHeight - haut - bas;
        var min = _min ?? points.Min(p => p.Valeur);
        var max = _max ?? points.Max(p => p.Valeur);
        if (max - min < 0.001) { min -= 1; max += 1; }
        var marge = _min is null ? (max - min) * 0.1 : 0;
        min -= marge; max += marge;
        var debut = points.Min(p => p.Date).DayNumber;
        var duree = Math.Max(1, points.Max(p => p.Date).DayNumber - debut);
        double X(DateOnly d) => gauche + (points.Select(p => p.Date).Distinct().Count() == 1 ? l / 2 : (d.DayNumber - debut) / (double)duree * l);
        double Y(double v) => haut + h - (v - min) / (max - min) * h;

        // Grille horizontale
        for (var i = 0; i <= 4; i++)
        {
            var v = min + (max - min) * i / 4;
            Children.Add(new Line { X1 = gauche, X2 = gauche + l, Y1 = Y(v), Y2 = Y(v), Stroke = Ui.Pinceau("Bord"), StrokeThickness = 1 });
            Placer(new TextBlock { Text = v.ToString("0.#", CultureInfo.CurrentCulture), FontSize = 11, Foreground = Ui.Pinceau("GrisDiscret") }, 4, Y(v) - 8);
        }
        // Dates
        foreach (var d in points.Select(p => p.Date).Distinct().OrderBy(d => d).Where((_, i) => i % Math.Max(1, points.Select(p => p.Date).Distinct().Count() / 6) == 0))
            Placer(new TextBlock { Text = d.ToString("dd/MM"), FontSize = 11, Foreground = Ui.Pinceau("GrisDiscret") }, X(d) - 14, haut + h + 8);

        // Séries
        var xLegende = gauche;
        foreach (var s in _series)
        {
            var ligne = new Polyline { Stroke = s.Couleur, StrokeThickness = 2.5, StrokeLineJoin = PenLineJoin.Round };
            foreach (var p in s.Points.OrderBy(p => p.Date)) ligne.Points.Add(new Point(X(p.Date), Y(p.Valeur)));
            Children.Add(ligne);
            foreach (var p in s.Points)
            {
                var point = new Ellipse { Width = 8, Height = 8, Fill = Ui.Pinceau("FondCarte"), Stroke = s.Couleur, StrokeThickness = 2, ToolTip = $"{p.Date:dd/MM/yyyy} : {p.Valeur:0.##} {_unite}" };
                Placer(point, X(p.Date) - 4, Y(p.Valeur) - 4);
            }
            var legende = new TextBlock { Text = "● " + s.Nom, Foreground = s.Couleur, FontSize = 12, FontWeight = FontWeights.SemiBold };
            Placer(legende, xLegende, 2);
            legende.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            xLegende += legende.DesiredSize.Width + 18;
        }
    }

    private void Placer(UIElement e, double x, double y)
    {
        SetLeft(e, x); SetTop(e, y);
        Children.Add(e);
    }
}
