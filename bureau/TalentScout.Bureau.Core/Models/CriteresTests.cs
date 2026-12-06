namespace TalentScout.Bureau.Core.Models;

/// <summary>Description d'un critère de test physique/technique : unité, sens et barème pour le score.</summary>
public sealed record CritereTest(TypeTest Type, string Libelle, string Unite, bool PlusPetitEstMieux, double Mauvais, double Excellent)
{
    /// <summary>Note de 0 à 100 : « Mauvais » vaut 0, « Excellent » vaut 100 (borné).</summary>
    public double Note(double valeur)
    {
        var t = (valeur - Mauvais) / (Excellent - Mauvais);
        return Math.Round(Math.Clamp(t, 0, 1) * 100, 1);
    }
}

public static class CriteresTests
{
    public static readonly IReadOnlyList<CritereTest> Tous =
    [
        new(TypeTest.Vitesse30m, "Vitesse (30 m)", "s", true, 5.2, 3.9),
        new(TypeTest.Endurance, "Endurance (VMA)", "km/h", false, 12, 20),
        new(TypeTest.Detente, "Détente verticale", "cm", false, 25, 70),
        new(TypeTest.Frappe, "Puissance de frappe", "km/h", false, 60, 120),
        new(TypeTest.Passes, "Précision de passe", "%", false, 50, 95),
        new(TypeTest.Dribble, "Parcours de dribble", "s", true, 14, 8.5),
    ];

    public static CritereTest De(TypeTest type) => Tous.First(c => c.Type == type);
}
