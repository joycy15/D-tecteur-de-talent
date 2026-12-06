namespace FootTalent.Models;

public class Favorite
{
    public int Id { get; set; }
    public int RecruiterId { get; set; }
    public AppUser? Recruiter { get; set; }
    public int PlayerId { get; set; }
    public Player? Player { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Note privée : visible uniquement par le recruteur qui l'a écrite.</summary>
public class PrivateNote
{
    public int Id { get; set; }
    public int RecruiterId { get; set; }
    public AppUser? Recruiter { get; set; }
    public int PlayerId { get; set; }
    public Player? Player { get; set; }
    public string Text { get; set; } = "";
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public static class ContactStatus
{
    public const string Pending = "En attente";
    public const string Accepted = "Accepté";
    public const string Refused = "Refusé";
}

public class ContactRequest
{
    public int Id { get; set; }
    public int RecruiterId { get; set; }
    public AppUser? Recruiter { get; set; }
    public int PlayerId { get; set; }
    public Player? Player { get; set; }
    public string Message { get; set; } = "";
    public string Status { get; set; } = ContactStatus.Pending;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
