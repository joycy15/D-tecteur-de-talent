namespace TalentScout.Web.Data;

public static class Roles
{
    public const string Joueur = "Joueur";
    public const string Recruteur = "Recruteur";
    public const string Admin = "Admin";

    public static readonly string[] Tous = [Joueur, Recruteur, Admin];
}
