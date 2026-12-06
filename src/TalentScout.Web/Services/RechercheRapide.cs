using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using TalentScout.Web.Models;

namespace TalentScout.Web.Services;

public sealed record Criteres(
    Poste? Poste, string? Pied, int? AgeMin, int? AgeMax, double? ScoreMin, string? Ville, bool Hausse, bool AvecMedias, string Texte)
{
    public bool EstVide => Poste is null && Pied is null && AgeMin is null && AgeMax is null && ScoreMin is null
                           && Ville is null && !Hausse && !AvecMedias && Texte == "";
}

/// <summary>
/// Recherche en une phrase : « milieu gaucher de moins de 17 ans à Douala avec un score d'au moins 60 ».
/// Règles simples et prévisibles (sans IA) : poste, pied fort, âge, score, ville, tendance, médias ; le reste sert de recherche sur le nom ou le club.
/// </summary>
public static class RechercheRapide
{
    private static string Normaliser(string s)
    {
        var d = s.ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();
        foreach (var c in d) if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
        return sb.ToString().Replace('\'', ' ').Replace('’', ' ');
    }

    public static Criteres Analyser(string? phrase, IEnumerable<string> villesConnues)
    {
        var t = " " + Normaliser(phrase ?? "") + " ";
        Poste? poste = null; string? pied = null; int? ageMin = null, ageMax = null; double? score = null; string? ville = null;
        bool hausse = false, medias = false;

        void Retirer(string motif) => t = Regex.Replace(t, motif, " ");

        // Âge
        var m = Regex.Match(t, @"(?:moins|jeunes?|maximum|max|<=?)\s*(?:de|d)?\s*(\d{2})\s*ans?");
        if (m.Success) { ageMax = int.Parse(m.Groups[1].Value) - (m.Value.Contains("moins") ? 1 : 0); Retirer(Regex.Escape(m.Value)); }
        m = Regex.Match(t, @"(?:plus|minimum|min|>=?)\s*(?:de|d)?\s*(\d{2})\s*ans?");
        if (m.Success) { ageMin = int.Parse(m.Groups[1].Value) + (m.Value.Contains("plus") ? 1 : 0); Retirer(Regex.Escape(m.Value)); }
        m = Regex.Match(t, @"\b(\d{2})\s*ans\b");
        if (m.Success && ageMin is null && ageMax is null) { ageMin = ageMax = int.Parse(m.Groups[1].Value); Retirer(Regex.Escape(m.Value)); }

        // Score
        m = Regex.Match(t, @"score\s*(?:d\s*au moins|au moins|superieur a|superieur|minimum|min|>=?|de|:)?\s*(\d{1,3})");
        if (!m.Success) m = Regex.Match(t, @"(?:au moins|minimum)\s*(\d{1,3})\s*(?:de\s*)?score");
        if (m.Success) { score = Math.Min(100, double.Parse(m.Groups[1].Value)); Retirer(Regex.Escape(m.Value)); }

        // Poste
        foreach (var (mot, p) in new[] { ("gardien", Poste.Gardien), ("defenseur", Poste.Defenseur), ("defenseurs", Poste.Defenseur), ("milieu", Poste.Milieu), ("milieux", Poste.Milieu), ("attaquant", Poste.Attaquant), ("attaquants", Poste.Attaquant) })
            if (Regex.IsMatch(t, $@"\b{mot}s?\b")) { poste = p; Retirer($@"\b{mot}s?\b"); break; }

        // Pied fort
        if (Regex.IsMatch(t, @"\bgauchers?\b|pied gauche")) { pied = "Gauche"; Retirer(@"\bgauchers?\b|pied gauche"); }
        else if (Regex.IsMatch(t, @"\bdroitiers?\b|pied droit")) { pied = "Droit"; Retirer(@"\bdroitiers?\b|pied droit"); }

        if (Regex.IsMatch(t, @"en hausse|progress")) { hausse = true; Retirer(@"en hausse|progress\w*"); }
        if (Regex.IsMatch(t, @"avec (?:des )?(?:medias?|videos?|photos?)")) { medias = true; Retirer(@"avec (?:des )?(?:medias?|videos?|photos?)"); }

        // Ville : on retrouve la ville connue citée dans la phrase.
        foreach (var v in villesConnues)
        {
            var nv = Normaliser(v);
            if (nv != "" && Regex.IsMatch(t, $@"\b{Regex.Escape(nv)}\b")) { ville = v; Retirer($@"\b{Regex.Escape(nv)}\b"); break; }
        }

        // Mots de liaison sans intérêt ; ce qui reste cherche dans le nom ou le club.
        Retirer(@"\b(?:de|du|des|d|a|au|aux|un|une|le|la|les|et|avec|qui|dont|joueurs?|ans?|score|pied|habitant|ville|club)\b");
        var reste = Regex.Replace(t, @"\s+", " ").Trim();
        return new Criteres(poste, pied, ageMin, ageMax, score, ville, hausse, medias, reste);
    }

    public static string Resume(Criteres c)
    {
        var parts = new List<string>();
        if (c.Poste is not null) parts.Add(c.Poste.Value.Libelle());
        if (c.Pied is not null) parts.Add("pied " + c.Pied.ToLowerInvariant());
        if (c.AgeMin is not null && c.AgeMax is not null && c.AgeMin == c.AgeMax) parts.Add($"{c.AgeMin} ans");
        else
        {
            if (c.AgeMin is not null) parts.Add($"âge ≥ {c.AgeMin}");
            if (c.AgeMax is not null) parts.Add($"âge ≤ {c.AgeMax}");
        }
        if (c.ScoreMin is not null) parts.Add($"score ≥ {c.ScoreMin:0.#}");
        if (c.Ville is not null) parts.Add(c.Ville);
        if (c.Hausse) parts.Add("en hausse");
        if (c.AvecMedias) parts.Add("avec médias");
        if (c.Texte != "") parts.Add($"« {c.Texte} »");
        return string.Join(" · ", parts);
    }
}
