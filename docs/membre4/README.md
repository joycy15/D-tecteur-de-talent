# Membre 4 — Matchs, score et classement

Le module `TalentScout.Matches` fournit la logique métier des matchs et du classement, sans dépendance à une interface ou à un stockage particulier.

## Capacités

- Saisir, modifier et supprimer un match avec score collectif, adversaire, compétition, minutes, note et statistiques individuelles.
- Déduire le résultat (victoire, nul, défaite) à partir du score du match.
- Calculer un score individuel sur 100 à partir de la note (45 %), des contributions (20 %), du temps de jeu (10 %), du résultat (15 %) et du fair-play (10 %).
- Rechercher et filtrer les matchs par joueur, période, adversaire, compétition, résultat, buts et note minimale.
- Classer les joueurs par score, puis par note moyenne, avec filtres de recherche, période, compétition et nombre minimal de matchs.

## Exemple

```csharp
var center = new MatchCenter();
center.Record(new PlayerMatch(
    Guid.NewGuid(), playerId, new DateOnly(2026, 11, 10), "Canon Yaounde", "Elite One", true,
    2, 0, 90, 1, 1, 2, 3, 2, 0, 0, 8.0));

var score = center.GetPlayerScore(playerId);
var matches = center.Search(new MatchSearchFilter(PlayerId: playerId, Result: MatchResult.Win));
var ranking = center.RankPlayers(playerNames, competition: "Elite One", minimumMatches: 3);
```

Les données restent en mémoire dans cette première version. L'application peut persister les mêmes contrats dans la base de données choisie par l'équipe.
