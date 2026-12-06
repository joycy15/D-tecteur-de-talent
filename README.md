# Détecteur de talents

Application web de détection de talents de footballeurs (projet de groupe).
C# : ASP.NET Core Blazor Server, Entity Framework Core, PostgreSQL.

## Lancer le projet

Il faut le SDK .NET 10 et Docker.

```bash
docker compose up -d          # lance PostgreSQL
cd TalentScout.Web
dotnet run                    # crée les tables et les données de démo au premier lancement
```

Au premier lancement, l'appli applique les migrations et ajoute 15 joueurs fictifs avec 8 matchs chacun.

## Comptes de démonstration

Mot de passe pour tous : `Demo123!` (démo en local uniquement)

| Email | Rôle |
| --- | --- |
| admin@demo.com | Admin |
| recruteur@demo.com | Recruteur |
| joueur@demo.com | Joueur (lié au joueur Éric Mbarga) |

## Base de données

La connexion est dans `TalentScout.Web/appsettings.json`. Après avoir modifié un modèle dans `Models/` :

```bash
dotnet tool install --global dotnet-ef     # une seule fois
cd TalentScout.Web
dotnet ef migrations add NomDeLaModification -o Data/Migrations
```

Les photos et vidéos vont dans `wwwroot/uploads/` (ignoré par Git). La base ne garde que leur adresse.

## Organisation du code

- `Models/` : Joueur, Match, PerformanceMatch, Media (écrit en équipe).
- `Data/` : base de données, rôles, données de démo (tâche 1).
- Les autres dossiers (`Services/`, `Pages/`...) sont ajoutés par chaque membre dans sa branche.
