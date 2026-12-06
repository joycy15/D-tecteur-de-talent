using TalentScout.Web.Data;

namespace TalentScout.Web.Models;

public class Favori
{
    public int Id { get; set; }
    public string RecruteurId { get; set; } = "";
    public int JoueurId { get; set; }
    public Joueur? Joueur { get; set; }
    public DateTime Date { get; set; } = DateTime.UtcNow;
}

/// <summary>Note privée : visible uniquement par le recruteur qui l'a écrite.</summary>
public class NotePrivee
{
    public int Id { get; set; }
    public string RecruteurId { get; set; } = "";
    public int JoueurId { get; set; }
    public Joueur? Joueur { get; set; }
    public string Texte { get; set; } = "";
    public DateTime Date { get; set; } = DateTime.UtcNow;
}

public enum StatutContact { EnAttente, Accepte, Refuse }

public class DemandeContact
{
    public int Id { get; set; }
    public string RecruteurId { get; set; } = "";
    public ApplicationUser? Recruteur { get; set; }
    public int JoueurId { get; set; }
    public Joueur? Joueur { get; set; }
    public string Message { get; set; } = "";
    public StatutContact Statut { get; set; } = StatutContact.EnAttente;
    public DateTime Date { get; set; } = DateTime.UtcNow;
}
