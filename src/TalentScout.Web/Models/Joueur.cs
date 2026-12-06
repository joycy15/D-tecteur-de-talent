namespace TalentScout.Web.Models;

public enum Poste { Gardien, Defenseur, Milieu, Attaquant }

public static class PosteExtensions
{
    /// <summary>Libellé affiché (avec l'accent).</summary>
    public static string Libelle(this Poste poste) => poste == Poste.Defenseur ? "Défenseur" : poste.ToString();
}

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

    // Recruteur qui a créé la fiche (il peut alors la modifier), facultatif.
    public string? CreeParId { get; set; }

    // Badge « profil vérifié » donné par un administrateur.
    public bool Verifie { get; set; }

    public List<PerformanceMatch> Performances { get; set; } = [];
    public List<Media> Medias { get; set; } = [];
}
