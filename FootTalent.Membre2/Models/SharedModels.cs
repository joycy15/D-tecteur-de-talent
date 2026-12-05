namespace FootTalent.Models;

// ===== PARTIES MEMBRES 3 et 4 (versions minimales, en LECTURE SEULE pour ton module) =====

/// <summary>Un match (membre 4).</summary>
public class MatchGame
{
    public int Id { get; set; }
    public DateTime Date { get; set; }
    public string Opponent { get; set; } = "";
}

/// <summary>Les stats d'un joueur pour un match (membre 4).</summary>
public class PlayerMatchStat
{
    public int Id { get; set; }
    public int PlayerId { get; set; }
    public Player? Player { get; set; }
    public int MatchGameId { get; set; }
    public MatchGame Match { get; set; } = null!;
    public int Minutes { get; set; }
    public int Goals { get; set; }
    public int Assists { get; set; }
    /// <summary>Note sur 10.</summary>
    public double Rating { get; set; }
}

/// <summary>Photo, vidéo ou lien YouTube (membre 3).</summary>
public class MediaItem
{
    public int Id { get; set; }
    public int PlayerId { get; set; }
    /// <summary>"Photo", "Video" ou "YouTube".</summary>
    public string Kind { get; set; } = "Photo";
    public string Url { get; set; } = "";
    public string Title { get; set; } = "";
    /// <summary>Masqué par la modération (admin).</summary>
    public bool IsHidden { get; set; }
}
