using System.Windows.Controls;
using TalentScout.Bureau.Core.Models;
using TalentScout.Bureau.Pages;

namespace TalentScout.Bureau;

public sealed record EntreeMenu(string Glyphe, string Libelle, string SousTitre, Func<UserControl> Creer);

/// <summary>Le menu dépend du rôle : chaque rôle ne voit que ses écrans.</summary>
public static class Navigation
{
    public static IEnumerable<EntreeMenu> MenuPour(Role role)
    {
        yield return new("", "Accueil", "Vue d'ensemble de ton espace", () => new AccueilPage());
        switch (role)
        {
            case Role.Admin:
                yield return new("", "Comptes", "Valider les clubs et recruteurs, activer ou désactiver des comptes", () => new ComptesPage());
                break;
        }
        yield return new("", "Mon compte", "Informations et mot de passe", () => new ComptePage());
    }
}
