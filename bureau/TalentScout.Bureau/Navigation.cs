using TalentScout.Bureau.Core.Services;
using System.Windows.Controls;
using TalentScout.Bureau.Core.Models;
using TalentScout.Bureau.Pages;

namespace TalentScout.Bureau;

public sealed record EntreeMenu(string Section, string Glyphe, string Libelle, string SousTitre, Func<UserControl> Creer);

/// <summary>Menu complet de chaque rôle, rangé par sections dans la barre latérale.</summary>
public static class Navigation
{
    public static IEnumerable<EntreeMenu> MenuPour(Role role)
    {
        const string General = "GÉNÉRAL", Analyse = "ANALYSE", Compte = "COMPTE";
        yield return new(General, "", "Accueil", "Vue d'ensemble de ton espace", () => new AccueilPage());
        switch (role)
        {
            case Role.Joueur:
                yield return new("MON ESPACE", "", "Ma fiche", "Mes matchs, mes tests physiques, mon score et mon évolution", () => new FicheJoueurPage(Services.Moi!.JoueurId ?? 0));
                yield return new("MON ESPACE", "", "Propositions", "Propositions de recrutement reçues des clubs et des recruteurs", () => new PropositionsPage());
                break;
            case Role.Club:
                yield return new("MON CLUB", "", "Mes joueurs", "L'effectif du club : inscription avec photo, fiches et tests physiques", () => new JoueursPage(monEffectif: true));
                yield return new("MON CLUB", "", "Matchs", "Matchs entre clubs : filtres, feuille de match, chronologie, vidéos", () => new MatchsPage());
                yield return new("MON CLUB", "", "Propositions", "Propositions envoyées par le club et reçues par ses joueurs", () => new PropositionsPage());
                yield return new("RECRUTEMENT", "", "Autres clubs", "Joueurs visibles des autres clubs, pour leur faire une proposition", () => new JoueursPage());
                break;
            case Role.Recruteur:
                yield return new("SCOUTING", "", "Recherche", "Joueurs visibles de tous les clubs : filtres par nom, poste, club et âge", () => new JoueursPage());
                yield return new("SCOUTING", "", "Favoris", "Joueurs suivis et notes privées", () => new FavorisPage());
                yield return new("SCOUTING", "", "Propositions", "Propositions envoyées et réponses des joueurs", () => new PropositionsPage());
                yield return new("SCOUTING", "", "Matchs", "Matchs entre clubs et vidéos", () => new MatchsPage());
                break;
            case Role.Admin:
                yield return new("ADMINISTRATION", "", "Comptes", "Valider les clubs et recruteurs, activer ou désactiver des comptes", () => new ComptesPage());
                yield return new("ADMINISTRATION", "", "Signalements", "Propositions signalées par des joueurs comme suspectes (arnaque, demande d'argent) : à garder ou supprimer", () => new PropositionsPage());
                yield return new("ADMINISTRATION", "", "Joueurs", "Tous les joueurs : consulter, activer ou désactiver", () => new JoueursPage());
                yield return new("ADMINISTRATION", "", "Matchs", "Tous les matchs (consultation)", () => new MatchsPage());
                break;
        }
        yield return new(Analyse, "", "Classement", "Classement par score talent, par club, poste et âge", () => new ClassementPage());
        if (role != Role.Joueur)
            yield return new(Analyse, "", "Comparer", "Évaluer deux joueurs côte à côte", () => new ComparaisonPage());
        if (role == Role.Joueur && Services.Moi is { } moi && Droits.EstJoueurIndependant(moi))
            yield return new("MON ESPACE", "", "Mes matchs", "Déclare tes matchs (ton club n'est pas dans l'application) et remplis ta feuille de match", () => new MatchsPage(mesMatchs: true));
        else if (role == Role.Joueur)
            yield return new(Analyse, "", "Matchs du club", "Matchs de mon club contre les autres clubs", () => new MatchsPage());
        yield return new(Analyse, "\uE8BD", "Assistant IA", "Discute avec l'IA de tout et de rien, et de foot avec tes données", () => new AssistantPage());
        yield return new(Compte, "\uE77B", "Mon compte", "Informations et mot de passe", () => new ComptePage());
        yield return new(Compte, "\uE713", "Paramètres", "Clé Gemini pour activer l'IA en ligne", () => new ParametresPage());
    }
}
