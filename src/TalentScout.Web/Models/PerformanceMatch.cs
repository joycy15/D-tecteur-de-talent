namespace TalentScout.Web.Models;

// Une ligne par joueur et par match.
public class PerformanceMatch
{
    public int Id { get; set; }
    public int JoueurId { get; set; }
    public Joueur? Joueur { get; set; }
    public int MatchId { get; set; }
    public Match? Match { get; set; }

    public int Minutes { get; set; }
    public int Buts { get; set; }
    public int PassesDecisives { get; set; }
    public int PassesCles { get; set; }
    public int TaclesGagnes { get; set; }
    public int Interceptions { get; set; }
    public int CartonsJaunes { get; set; }
    public int CartonsRouges { get; set; }
    // Raison des cartons reçus (faute, contestation…). Une ligne n'existe que si le joueur a joué ce match.
    public string MotifCartons { get; set; } = "";
    public double Note { get; set; } // note sur 10
}
