using TalentScout.Bureau.Core.Models;

namespace TalentScout.Bureau.Core.Services;

/// <summary>
/// Toutes les règles « qui a le droit de quoi » au même endroit (testées dans DroitsTests).
/// joueur = sa fiche ; club = ses joueurs et ses matchs ; recruteur = joueurs actifs ;
/// admin = vue d'ensemble : il ne crée ni ne modifie joueurs et matchs, il active/désactive les comptes et les joueurs.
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

    /// <summary>Joueur sans club dans l'application : il saisit lui-même sa fiche, ses tests et ses matchs (« déclaré par le joueur »).</summary>
    public static bool EstJoueurIndependant(Utilisateur u) => u.Role == Role.Joueur && u.JoueurId != null && u.ClubId == null;

    public static bool PeutModifierJoueur(Utilisateur u, Joueur j) =>
        EstStaffDuClub(u, j.ClubId) || (EstJoueurIndependant(u) && u.JoueurId == j.Id && j.ClubId == null);

    /// <summary>Seul l'admin active ou désactive un joueur (un club ne peut pas le cacher aux recruteurs).</summary>
    public static bool PeutActiverJoueur(Utilisateur u) => u.Role == Role.Admin;

    public static bool PeutModifierMatch(Utilisateur u, Match m) =>
        EstStaffDuClub(u, m.ClubDomicileId) || EstStaffDuClub(u, m.ClubExterieurId) ||
        (EstJoueurIndependant(u) && m.CreeParId == u.Id);

    /// <summary>Un club ou un recruteur validé peut proposer à un joueur visible, sauf un club à son propre joueur.</summary>
    public static bool PeutProposer(Utilisateur u, Joueur j) =>
        u.Actif && u.Valide && j.VisibleRecruteurs &&
        (u.Role == Role.Recruteur || (u.Role == Role.Club && u.ClubId != j.ClubId));

    public static bool PeutRepondreProposition(Utilisateur u, Proposition p) =>
        u.Role == Role.Joueur && u.JoueurId == p.JoueurId;
}
