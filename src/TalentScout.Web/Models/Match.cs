namespace TalentScout.Web.Models;

public class Match
{
    public int Id { get; set; }
    public DateOnly Date { get; set; }
    public string Adversaire { get; set; } = "";
    public string Competition { get; set; } = "";
    public bool Domicile { get; set; } = true;
    public int ButsEquipe { get; set; }
    public int ButsAdversaire { get; set; }

    public List<PerformanceMatch> Performances { get; set; } = [];
}
