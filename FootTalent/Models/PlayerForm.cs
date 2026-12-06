using System.ComponentModel.DataAnnotations;

namespace FootTalent.Models;

/// <summary>Modèle du formulaire « Enregistrer / modifier un joueur ».</summary>
public class PlayerForm
{
    [Required(ErrorMessage = "Le nom est obligatoire.")]
    [StringLength(80, MinimumLength = 2, ErrorMessage = "Le nom doit faire entre 2 et 80 caractères.")]
    public string Name { get; set; } = "";

    [Range(10, 45, ErrorMessage = "L'âge doit être compris entre 10 et 45 ans.")]
    public int Age { get; set; } = 16;

    [Required(ErrorMessage = "Choisis un poste.")]
    public string Position { get; set; } = "Milieu";

    [Required(ErrorMessage = "Choisis le pied fort.")]
    public string PreferredFoot { get; set; } = "Droit";

    [StringLength(60)]
    public string City { get; set; } = "";

    [StringLength(80)]
    public string Club { get; set; } = "";

    public string? PhotoUrl { get; set; }

    public static PlayerForm From(Player p) => new()
    {
        Name = p.Name, Age = p.Age, Position = p.Position, PreferredFoot = p.PreferredFoot,
        City = p.City, Club = p.Club, PhotoUrl = p.PhotoUrl
    };
}
