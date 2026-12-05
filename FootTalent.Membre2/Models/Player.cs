namespace FootTalent.Models;

// ===== TA PARTIE (MEMBRE 2) =====
public class Player
{
    public int Id { get; set; }

    /// <summary>Compte du joueur (peut être vide si c'est un recruteur qui l'a enregistré).</summary>
    public int? UserId { get; set; }
    public AppUser? User { get; set; }

    /// <summary>Recruteur qui a enregistré le joueur.</summary>
    public int? CreatedByRecruiterId { get; set; }

    public string Name { get; set; } = "";
    public int Age { get; set; }
    public string Position { get; set; } = "Milieu";
    public string PreferredFoot { get; set; } = "Droit";
    public string City { get; set; } = "";
    public string Club { get; set; } = "";
    public string? PhotoUrl { get; set; }

    /// <summary>Badge « Profil vérifié » (donné par l'admin).</summary>
    public bool IsVerified { get; set; }
}

public static class Positions
{
    public static readonly string[] All = { "Gardien", "Défenseur", "Milieu", "Attaquant" };

    public static string Plural(string position) => position switch
    {
        "Gardien" => "gardiens",
        "Défenseur" => "défenseurs",
        "Milieu" => "milieux",
        "Attaquant" => "attaquants",
        _ => "joueurs"
    };
}

public static class Feet
{
    public static readonly string[] All = { "Droit", "Gauche", "Les deux" };
}
