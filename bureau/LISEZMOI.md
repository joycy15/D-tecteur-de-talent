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

1. Démarrer PostgreSQL. Le plus simple, à la racine du dépôt : `docker compose up -d`
   (utilisateur/mot de passe `talentscout`). Sinon, adapter la chaîne de connexion.
2. Lancer l'application :
   ```powershell
   dotnet run --project bureau/TalentScout.Bureau
   ```
   Au premier lancement, la base `talentscout_bureau` est créée et remplie avec des données de démonstration.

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

Un joueur crée son compte avec l'e-mail que son club a saisi sur sa fiche.

## Générer le .exe

```powershell
dotnet publish bureau/TalentScout.Bureau -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publication
```
Le fichier `publication/TalentScout.exe` (avec `appsettings.json` à côté) se lance sans installer .NET.

## Tests

```powershell
dotnet test tests/TalentScout.Bureau.Tests
```
Les règles (connexion, droits par rôle, score, classements, propositions) sont dans
`bureau/TalentScout.Bureau.Core` et testées sans interface.
