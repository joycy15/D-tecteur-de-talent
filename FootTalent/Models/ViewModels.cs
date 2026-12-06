namespace FootTalent.Models;

public enum Trend { NotEnough, Up, Down }

/// <summary>Un point de la courbe d'évolution (score après chaque match).</summary>
public record ScorePoint(int MatchNumber, DateTime Date, string Opponent, double Rating, double Score);

/// <summary>Tout ce qu'il faut pour afficher une fiche joueur.</summary>
public class PlayerFiche
{
    public Player Player { get; set; } = null!;
    public List<PlayerMatchStat> Stats { get; set; } = new();
    public List<MediaItem> Media { get; set; } = new();
    public List<ScorePoint> History { get; set; } = new();
    public double? Score { get; set; }
    public Trend Trend { get; set; }
}

/// <summary>Ligne de liste (recherche, favoris...).</summary>
public class PlayerSummary
{
    public Player Player { get; set; } = null!;
    public double? Score { get; set; }
    public Trend Trend { get; set; }
    public int MatchCount { get; set; }
}

public class FavoriteItem
{
    public PlayerSummary Summary { get; set; } = null!;
    public string NoteText { get; set; } = "";
    public DateTime AddedAt { get; set; }
}

/// <summary>« Mon niveau » : rang parmi les joueurs du même poste et de la même tranche d'âge.</summary>
public class LevelInfo
{
    public int? Rank { get; set; }
    public int GroupSize { get; set; }
    public string Position { get; set; } = "";
    public string AgeLabel { get; set; } = "";
    public double? PlayerScore { get; set; }
    public double? GroupAverage { get; set; }

    public string RankSentence => Rank == null
        ? ""
        : $"{Ordinal(Rank.Value)} sur {GroupSize} {Positions.Plural(Position)} {AgeLabel}";

    public static string Ordinal(int n) => n == 1 ? "1er" : $"{n}e";
}

public class PlayerAdvice
{
    public string Summary { get; set; } = "";
    public List<string> Strengths { get; set; } = new();
    public List<string> Weaknesses { get; set; } = new();
    /// <summary>true = réponse de l'IA en ligne ; false = message de secours basé sur les stats.</summary>
    public bool FromAi { get; set; }
}
