# TalentScout — application de bureau (Windows)

Application WPF (.NET 10) de gestion de club et de détection de talents.
Toutes les installations se connectent à **la même base PostgreSQL centrale** :
un club, un recruteur ou un joueur voit les mêmes données depuis son propre PC.

## Rôles

| Rôle | Ce qu'il fait |
|---|---|
| Joueur | ses stats de match et tests physiques, ses courbes, son classement, les propositions reçues |
| Club | ses joueurs (avec photo), ses matchs contre les autres clubs, les tests physiques |
| Recruteur | recherche parmi les joueurs visibles de tous les clubs, favoris, propositions (indépendant ou rattaché à un club) |
| Admin | valide les clubs et recruteurs, désactive des comptes, modère |

## Lancer (PowerShell, Windows)

1. Avoir PostgreSQL qui tourne : soit PostgreSQL installé sur le PC (avec pgAdmin), soit Docker (`docker compose up -d` à la racine).
2. Lancer l'application :
   ```powershell
   dotnet run --project bureau/TalentScout.Bureau
   ```
   Si la connexion par défaut échoue, une fenêtre demande le serveur, l'utilisateur (`postgres`) et son mot de passe
   (celui choisi à l'installation de PostgreSQL). La base `eclosion` et les données de démonstration sont alors créées
   automatiquement, et ces réglages sont mémorisés pour ce PC (`%LOCALAPPDATA%\TalentScout\connexion.txt`, à supprimer pour les redemander).

La chaîne de connexion est dans `bureau/TalentScout.Bureau/appsettings.json`
(`ConnectionStrings:Central`), ou dans la variable d'environnement `TALENTSCOUT_DB`.
Pour une vraie base centrale, chaque poste met l'adresse du même serveur PostgreSQL.

## Comptes de démonstration (mot de passe `Demo123!`)

| E-mail | Rôle |
|---|---|
| admin@demo.com | Admin |
| club@demo.com | Club (AS Étoile) — club2@demo.com pour FC Horizon |
| recruteur@demo.com | Recruteur indépendant |
| joueur@demo.com | Joueur (AS Étoile) |
| nouveau@demo.com | Recruteur en attente de validation (connexion refusée) |
| ancien@demo.com | Compte désactivé (connexion refusée) |

Quand un club ajoute un joueur, son compte est créé automatiquement (e-mail de la fiche, mot de passe par défaut `Joueur123!`) ; à sa première connexion, le joueur doit choisir son propre mot de passe. Les autres joueurs des clubs de démo ont aussi un compte de ce type.
Un joueur sans club (indépendant) crée lui-même son compte depuis l'écran de connexion (date de naissance et poste demandés).
Le joueur indépendant remplit lui-même sa fiche, ses tests physiques, ses vidéos et ses matchs (menu « Mes matchs » : son équipe et l'adversaire sont des clubs hors application, il ne remplit que sa propre ligne). Ces saisies sont marquées « Déclaré par le joueur » (non vérifiées par un club).

## Ce que fait chaque écran

- **Joueurs** (club) : inscription avec photo, visibilité pour les recruteurs, fiche avec matchs joués, tests physiques datés
  (vitesse 30 m, endurance, détente, frappe, passes, dribble), score, rangs et courbes.
- **Matchs** : un match oppose deux clubs. Liste filtrable (championnat, saison, club, dates, état) ; détail en onglets :
  feuille de match (seuls les joueurs qui ont joué ont une ligne), chronologie (buts, passes décisives, cartons avec motif…),
  statistiques des deux équipes face à face, vidéos (lien YouTube ou fichier importé), notes.
- **Classement** : score talent par club ou sur toute la base, filtres poste / âge / score minimum.
- **Comparer** : deux joueurs côte à côte (statistiques, tests, courbes).
- **Propositions** : un club ou un recruteur (même indépendant) envoie un essai, un prêt, un transfert ou une prise de contact ;
  le joueur accepte, refuse ou signale ; l'admin modère les signalements.

**Score talent /100** = 70 % score des matchs (formule du membre 4 : note 45 %, contribution 20 %, minutes 10 %,
résultats 15 %, discipline 10 %) + 30 % tests physiques (dernier résultat de chaque critère, noté sur 100).

## IA (Gemini)

Le plus simple : menu **Paramètres** de l'appli → coller une clé créée sur https://aistudio.google.com/apikey → « Enregistrer et tester ». La clé est gardée sur le PC (`%LOCALAPPDATA%\TalentScout\gemini.txt`), jamais dans git. Autres possibilités : variable d'environnement `GEMINI_API_KEY` ou `appsettings.json` (`Gemini:ApiKey`).

L'**Assistant IA** (menu de gauche, tous les rôles) est une conversation football qui répond à partir des données de l'utilisateur connecté (conseils pour un joueur, composition et analyse de match pour un club, recherche pour un recruteur). Sans clé, il donne des réponses de secours par règles.
Sans clé, chaque bouton ✨ donne une **réponse de secours** calculée par des règles (l'appli marche quand même).

| Rôle | Aide de l'IA |
|---|---|
| Joueur | conseils d'entraînement et potentiel (fiche ou « Ma fiche ») |
| Club | résumé de l'effectif (« Mes joueurs »), comparaison commentée (« Comparer ») |
| Recruteur | recherche en langage naturel (« Classement »), fiche résumé d'un joueur |
| Admin | analyse du risque d'une proposition signalée (« Signalements ») |

L'IA aide la décision, elle ne la prend pas : elle remplit des filtres ou écrit un avis, l'utilisateur décide.

## Générer le .exe

```powershell
dotnet publish bureau/TalentScout.Bureau -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publication
```
Le fichier `publication/eclosion.exe` (icône : le logo ballon, avec `appsettings.json` à côté) se lance sans installer .NET.
Plus simple : double-cliquer sur `bureau/publier.cmd`, qui fait la même chose.
Pour l'installer sur un autre PC, copier le dossier `publication` et mettre dans `appsettings.json` l'adresse du serveur PostgreSQL commun.

## Tests

```powershell
dotnet test tests/TalentScout.Bureau.Tests
```
Les règles (connexion, droits par rôle, score, classements, propositions) sont dans
`bureau/TalentScout.Bureau.Core` et testées sans interface.
