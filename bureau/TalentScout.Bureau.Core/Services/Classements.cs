namespace TalentScout.Bureau.Core.Services;

/// <summary>Outils d'âge partagés (complétés à l'étape des classements).</summary>
public static partial class Classements
{
    public static int Age(DateOnly naissance, DateOnly aujourdhui)
    {
        var age = aujourdhui.Year - naissance.Year;
        if (naissance > aujourdhui.AddYears(-age)) age--;
        return age;
    }
}
