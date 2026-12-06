namespace TalentScout.Web.Models;

public enum MediaKind { Photo, Video, YouTube }

public class Media
{
    public int Id { get; set; }
    public int JoueurId { get; set; }
    public Joueur? Joueur { get; set; }

    public MediaKind Type { get; set; }
    public string Titre { get; set; } = "";
    // Adresse du fichier dans wwwroot/uploads, ou lien YouTube. Le fichier n'est jamais stocké dans la base.
    public string Url { get; set; } = "";
    public DateTime DateAjout { get; set; } = DateTime.UtcNow;
    public bool Signale { get; set; }
}
