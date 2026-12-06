namespace TalentScout.Web.Models;

/// <summary>Message adressé à un utilisateur, affiché dans la cloche de l'application.</summary>
public class Notification
{
    public int Id { get; set; }
    public string UserId { get; set; } = "";
    public string Texte { get; set; } = "";
    public string? Lien { get; set; }
    public DateTime Date { get; set; } = DateTime.UtcNow;
    public bool Lue { get; set; }
}
