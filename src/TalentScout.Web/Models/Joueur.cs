namespace TalentScout.Web.Models;

public enum Poste { Gardien, Defenseur, Milieu, Attaquant }

public class Joueur
{
    public int Id { get; set; }
    public string Nom { get; set; } = "";
    public string Prenom { get; set; } = "";
    public DateOnly DateNaissance { get; set; }
    public Poste Poste { get; set; }
    public string PiedFort { get; set; } = "Droit";
    public string Ville { get; set; } = "";
    public string Club { get; set; } = "";
    public string? PhotoUrl { get; set; }

    // Compte utilisateur du joueur (pour l'espace joueur), facultatif.
    public string? UserId { get; set; }

    public List<PerformanceMatch> Performances { get; set; } = [];
    public List<Media> Medias { get; set; } = [];
}
