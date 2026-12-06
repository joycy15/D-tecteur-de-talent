namespace TalentScout.Web.Services;

public sealed record PointNote(DateOnly Date, double Note, string Adversaire);

public sealed record SerieNotes(string Nom, string Couleur, IReadOnlyList<PointNote> Points);

/// <summary>Calculs de position pour les graphiques SVG (séparés de l'affichage pour pouvoir être testés).</summary>
public static class GraphiqueGeometrie
{
    public const double Largeur = 640, Hauteur = 280, MargeGauche = 36, MargeDroite = 16, MargeHaut = 14, MargeBas = 34;
    public const double NoteMax = 10;
    public static readonly string[] Palette = ["#f478ad", "#6cb6ff", "#f2c14e"];

    public static IReadOnlyList<SerieNotes> SerieDe(FicheJoueur fiche) =>
        [new SerieNotes(fiche.Resume.NomComplet, Palette[0],
            fiche.Matchs.OrderBy(m => m.Date).Select(m => new PointNote(m.Date, m.Note, m.Adversaire)).ToList())];

    public static double X(DateOnly date, DateOnly debut, DateOnly fin)
    {
        var utile = Largeur - MargeGauche - MargeDroite;
        var jours = fin.DayNumber - debut.DayNumber;
        return jours <= 0 ? MargeGauche + utile / 2 : MargeGauche + utile * (date.DayNumber - debut.DayNumber) / jours;
    }

    /// <summary>Hauteur de la note : l'axe va de <paramref name="min"/> à <paramref name="max"/> (0 à 10 par défaut).</summary>
    public static double Y(double note, double min = 0, double max = NoteMax)
    {
        var utile = Hauteur - MargeHaut - MargeBas;
        return MargeHaut + utile * (1 - (Math.Clamp(note, min, max) - min) / (max - min));
    }

    /// <summary>Axe resserré autour des notes (au moins 4 points d'écart, jamais hors de 0 à 10) pour bien voir les variations.</summary>
    public static (int Min, int Max) Axe(IEnumerable<double> notes)
    {
        var liste = notes.ToList();
        if (liste.Count == 0) return (0, 10);
        var min = Math.Max(0, (int)Math.Floor(liste.Min()) - 1);
        var max = Math.Min(10, (int)Math.Ceiling(liste.Max()) + 1);
        while (max - min < 4) { if (min > 0) min--; if (max - min < 4 && max < 10) max++; }
        return (min, max);
    }

    /// <summary>Moyenne des <paramref name="taille"/> dernières notes, à chaque match (dates croissantes).</summary>
    public static IReadOnlyList<PointNote> MoyenneMobile(IReadOnlyList<PointNote> points, int taille = 3)
    {
        var tries = points.OrderBy(p => p.Date).ToList();
        return tries.Select((p, i) =>
            new PointNote(p.Date, Math.Round(tries.Skip(Math.Max(0, i - taille + 1)).Take(Math.Min(taille, i + 1)).Average(x => x.Note), 2), p.Adversaire)).ToList();
    }

    public static string Trace(IReadOnlyList<PointNote> points, DateOnly debut, DateOnly fin, double min = 0, double max = NoteMax) =>
        string.Join(" ", points.OrderBy(p => p.Date).Select(p =>
            FormattableString.Invariant($"{X(p.Date, debut, fin):0.#},{Y(p.Note, min, max):0.#}")));
}
