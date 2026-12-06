# Détecteur de talents

Application web de détection de talents de footballeurs (projet de groupe).
C# : ASP.NET Core Blazor Server, Entity Framework Core, PostgreSQL.

## Ce que fait l'application

- **Connexion** avec trois rôles : Joueur, Recruteur, Admin (ASP.NET Identity).
- **Joueurs** : liste avec filtres (poste, âge, ville, pied fort, score, tendance, avec médias) et fiche détaillée.
- **Score** : formule du membre 4 (note 45 %, contribution 20 %, temps de jeu 10 %, résultats 15 %, discipline 10 %), tendance (3 derniers matchs contre les précédents), rang parmi les joueurs du même poste et de la même tranche d'âge.
- **Application Windows (WPF)** : `FootTalent/`, version bureau de Travis, aussi sur PostgreSQL (base `foottalent`, voir son README).
- **Recruteur** : favoris, note privée (visible par lui seul) et demande de contact depuis la fiche joueur ; pages Favoris et Contacts.
- **Joueur** : page « Mon espace » (score, tendance, niveau comparé, évolution match par match, demandes de contact à accepter ou refuser).
- **Médias** : photos et vidéos importées depuis l'ordinateur ou le téléphone, capture avec la caméra du navigateur, liens YouTube.
- **IA** : fiche résumé d'un joueur (points forts, points faibles, points à vérifier, prochains matchs). Gemini si une clé est configurée, sinon repli automatique sur la tendance.

## Lancer le projet

Il faut le SDK .NET 10 et PostgreSQL (soit avec Docker, soit installé sur le PC).

1. Créer la base PostgreSQL :
   - **Avec Docker** : `docker compose up -d` (à la racine du dépôt, le fichier `docker-compose.yml` est fourni).
   - **Sans Docker** : dans pgAdmin ou psql, lancer l'une après l'autre
     `CREATE USER talentscout WITH PASSWORD 'talentscout' CREATEDB;`
     `CREATE DATABASE talentscout OWNER talentscout;`
2. Lancer l'application :
   ```bash
   cd src/TalentScout.Web
   dotnet run
   ```

Au premier lancement, l'appli applique les migrations et ajoute 15 joueurs fictifs avec 8 matchs chacun.
La connexion à la base se règle dans `src/TalentScout.Web/appsettings.json`.

## Comptes de démonstration

Mot de passe pour tous : `Demo123!` (démo en local uniquement)

| Email | Rôle |
| --- | --- |
| admin@demo.com | Admin |
| recruteur@demo.com | Recruteur |
| joueur@demo.com | Joueur (lié au joueur Éric Mbarga) |

## IA avec Gemini (facultatif)

Sans clé, la fiche IA utilise le repli sur la tendance. Pour activer Gemini, sans écrire la clé dans le code :

```bash
cd src/TalentScout.Web
dotnet user-secrets set "Gemini:ApiKey" "VOTRE_CLE"
```

## Tests

```bash
dotnet test
```

## Organisation du dépôt

- `src/TalentScout.Web` : le site (pages, services, base de données, médias).
- `src/TalentScout.Ai` : la bibliothèque IA (membre 5).
- `tests/` : tests unitaires du site et de l'IA.
- `docs/` : documentation par membre.

## Base de données

Après avoir modifié un modèle dans `Models/` :

```bash
dotnet tool install --global dotnet-ef     # une seule fois
cd src/TalentScout.Web
dotnet ef migrations add NomDeLaModification -o Data/Migrations
```

Les photos et vidéos vont dans `wwwroot/uploads/` (ignoré par Git). La base ne garde que leur adresse.
