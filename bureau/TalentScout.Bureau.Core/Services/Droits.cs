using TalentScout.Bureau.Core.Models;

namespace TalentScout.Bureau.Core.Services;

/// <summary>
/// Toutes les règles « qui a le droit de quoi » au même endroit (testées dans DroitsTests).
/// joueur = sa fiche ; club = ses joueurs et ses matchs ; recruteur = joueurs visibles ; admin = tout.
/// </summary>
public static class Droits
{
    public static bool EstStaffDuClub(Utilisateur u, int? clubId) =>
        u.Role == Role.Club && clubId != null && u.ClubId == clubId;

    public static bool PeutVoirJoueur(Utilisateur u, Joueur j) => u.Role switch
    {
        Role.Admin => true,
        Role.Joueur => u.JoueurId == j.Id,
        Role.Club => u.ClubId == j.ClubId || j.VisibleRecruteurs,
        Role.Recruteur => j.VisibleRecruteurs,
        _ => false,
    };

    public static bool PeutModifierJoueur(Utilisateur u, Joueur j) =>
        u.Role == Role.Admin || EstStaffDuClub(u, j.ClubId);

    public static bool PeutModifierMatch(Utilisateur u, Match m) =>
        u.Role == Role.Admin || EstStaffDuClub(u, m.ClubDomicileId) || EstStaffDuClub(u, m.ClubExterieurId);

    /// <summary>Un club ou un recruteur validé peut proposer à un joueur visible, sauf un club à son propre joueur.</summary>
    public static bool PeutProposer(Utilisateur u, Joueur j) =>
        u.Actif && u.Valide && j.VisibleRecruteurs &&
        (u.Role == Role.Recruteur || (u.Role == Role.Club && u.ClubId != j.ClubId));

    public static bool PeutRepondreProposition(Utilisateur u, Proposition p) =>
        u.Role == Role.Joueur && u.JoueurId == p.JoueurId;
}
