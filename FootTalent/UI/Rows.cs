using System.Windows;
using System.Windows.Media;
using FootTalent.Models;

namespace FootTalent.UI;

// Petites classes « prêtes à afficher » : elles contiennent déjà les textes et couleurs,
// le XAML n'a plus qu'à les lier. Aucune logique métier ici.

public sealed class PlayerRow
{
    public int Id { get; init; }
    public string Name { get; init; } = "";
    public string Initials { get; init; } = "";
    public Brush AvatarBrush { get; init; } = Brushes.Gray;
    public string Position { get; init; } = "";
    public Brush PositionFore { get; init; } = Brushes.Black;
    public Brush PositionBack { get; init; } = Brushes.LightGray;
    public string Club { get; init; } = "";
    public string City { get; init; } = "";
    public string ClubCity { get; init; } = "";
    public string AgeText { get; init; } = "";
    public string MatchesText { get; init; } = "";
    public string ScoreText { get; init; } = "";
    public Brush ScoreBrush { get; init; } = Brushes.Gray;
    public string TrendText { get; init; } = "";
    public Brush TrendFore { get; init; } = Brushes.Black;
    public Brush TrendBack { get; init; } = Brushes.LightGray;
    public Visibility VerifiedVisibility { get; init; } = Visibility.Collapsed;

    public static PlayerRow From(PlayerSummary s)
    {
        var p = s.Player;
        var (fill, initials) = UiKit.Avatar(p.Name, p.PhotoUrl, p.Position);
        var (pf, pb) = UiKit.PositionColors(p.Position);
        var (trendText, trendFore, trendBack) = UiKit.TrendInfo(s.Trend);

        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(p.Club)) parts.Add(p.Club);
        if (!string.IsNullOrWhiteSpace(p.City)) parts.Add(p.City);

        return new PlayerRow
        {
            Id = p.Id,
            Name = p.Name,
            Initials = initials,
            AvatarBrush = fill,
            Position = p.Position,
            PositionFore = pf,
            PositionBack = pb,
            Club = string.IsNullOrWhiteSpace(p.Club) ? "—" : p.Club,
            City = string.IsNullOrWhiteSpace(p.City) ? "—" : p.City,
            ClubCity = parts.Count == 0 ? "Club non renseigné" : string.Join(" · ", parts),
            AgeText = p.Age + " ans",
            MatchesText = s.MatchCount == 1 ? "1 match" : s.MatchCount + " matchs",
            ScoreText = UiKit.Num(s.Score),
            ScoreBrush = UiKit.ScoreBrush(s.Score),
            TrendText = trendText,
            TrendFore = trendFore,
            TrendBack = trendBack,
            VerifiedVisibility = p.IsVerified ? Visibility.Visible : Visibility.Collapsed
        };
    }
}

public sealed class MatchRow
{
    public string DateText { get; init; } = "";
    public string Opponent { get; init; } = "";
    public int Minutes { get; init; }
    public int Goals { get; init; }
    public int Assists { get; init; }
    public string RatingText { get; init; } = "";
    public Brush RatingBrush { get; init; } = Brushes.Black;

    public static MatchRow From(PlayerMatchStat s) => new()
    {
        DateText = s.Match.Date.ToString("dd/MM/yyyy"),
        Opponent = s.Match.Opponent,
        Minutes = s.Minutes,
        Goals = s.Goals,
        Assists = s.Assists,
        RatingText = s.Rating.ToString("0.#"),
        // la note est sur 10 : on la colore comme un score sur 100
        RatingBrush = UiKit.ScoreBrush(s.Rating * 10)
    };
}

public sealed class HistoryRow
{
    public string MatchText { get; init; } = "";
    public string Opponent { get; init; } = "";
    public string RatingText { get; init; } = "";
    public string ScoreText { get; init; } = "";
    public Brush ScoreBrush { get; init; } = Brushes.Black;
    public string DeltaText { get; init; } = "";
    public Brush DeltaBrush { get; init; } = Brushes.Gray;
}

public sealed class FavoriteRow
{
    public int PlayerId { get; init; }
    public string Name { get; init; } = "";
    public string Initials { get; init; } = "";
    public Brush AvatarBrush { get; init; } = Brushes.Gray;
    public string Position { get; init; } = "";
    public Brush PositionFore { get; init; } = Brushes.Black;
    public Brush PositionBack { get; init; } = Brushes.LightGray;
    public string AgeText { get; init; } = "";
    public string ScoreText { get; init; } = "";
    public Brush ScoreBrush { get; init; } = Brushes.Gray;
    public string TrendText { get; init; } = "";
    public Brush TrendFore { get; init; } = Brushes.Black;
    public Brush TrendBack { get; init; } = Brushes.LightGray;
    public string NoteText { get; init; } = "";
    public string AddedText { get; init; } = "";
}

public sealed class ContactRow
{
    public int Id { get; init; }
    public int PlayerId { get; init; }
    public string Name { get; init; } = "";
    public string Initials { get; init; } = "";
    public Brush AvatarBrush { get; init; } = Brushes.Gray;
    public string DateText { get; init; } = "";
    public string Message { get; init; } = "";
    public Visibility MessageVisibility { get; init; } = Visibility.Collapsed;
    public string Status { get; init; } = "";
    public Brush StatusFore { get; init; } = Brushes.Black;
    public Brush StatusBack { get; init; } = Brushes.LightGray;
    public Visibility ActionsVisibility { get; init; } = Visibility.Collapsed;
}

public sealed class AccountRow
{
    public int Id { get; init; }
    public string Name { get; init; } = "";
    public string Email { get; init; } = "";
    public string Initials { get; init; } = "";
    public Brush AvatarBrush { get; init; } = Brushes.Gray;
    public string Role { get; init; } = "";
    public Brush RoleFore { get; init; } = Brushes.Black;
    public Brush RoleBack { get; init; } = Brushes.LightGray;
}
