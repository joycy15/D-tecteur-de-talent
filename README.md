# Détecteur de talents

Application web de détection de talents de footballeurs (projet de groupe).
C# : ASP.NET Core Blazor Server, Entity Framework Core, PostgreSQL.

## Ce que fait l'application, par rôle

| | Joueur | Recruteur | Admin |
| --- | --- | --- | --- |
| Voir sa propre fiche, son score, son évolution, son niveau | oui | – | – |
| Parcourir tous les joueurs (recherche, filtres, recherche rapide en une phrase) | non | oui | oui |
| Comparer 2 ou 3 joueurs (IA) et générer une fiche résumé IA | non | oui | oui |
| Conseils personnalisés (IA) | oui | – | – |
| Page de gestion d'un joueur (photo de profil, matchs, médias) | la sienne | celles qu'il a créées | toutes |
| Ajouter un match, modifier une fiche | la sienne | celles qu'il a créées | toutes |
| Créer un joueur | non | oui | oui |
| Photos, vidéos, liens YouTube | les siens | ceux de ses fiches | tous |
| Signaler un média | – | oui | – |
| Favoris, notes privées, demande de contact | non | oui (compte validé) | oui |
| Accepter ou refuser une demande de contact | oui | – | – |
| Valider un recruteur, désactiver un compte, badge « vérifié », supprimer un joueur | non | non | oui |
| Tableau de bord, modération des médias, toutes les demandes de contact | non | non | oui |

Autres points :

- **Score** : formule du membre 4 (note 45 %, contribution 20 %, temps de jeu 10 %, résultats 15 %, discipline 10 %), tendance (3 derniers matchs contre les précédents), rang parmi les joueurs du même poste et de la même tranche d'âge.
- **Compte** : connexion par e-mail et mot de passe, inscription (joueur ou recruteur), mot de passe oublié par lien, comptes désactivables par l'administrateur (déconnexion immédiate).
- **Gestion d'un joueur** (`/joueurs/{id}/gestion`) : photo de profil, informations, matchs et médias au même endroit. Un match est partagé entre plusieurs joueurs (« ajouter à un match existant ») ; chaque joueur a sa participation : a joué ou non (sinon le match n'est pas dans sa liste), minutes, buts, passes décisives, passes clés, tacles, interceptions, cartons jaunes et rouges avec leur motif, note.
- **Notifications** : cloche 🔔 dans le menu avec le nombre de non lues (nouvelle demande de contact et réponse, compte validé ou réactivé, fiche vérifiée, média signalé, nouveau recruteur à valider).
- **Graphiques** : courbe des notes sur la saison (avec moyenne des 3 derniers matchs) sur la fiche joueur et « Mon espace », barres de score et courbes superposées dans « Comparer ».
- **Médias** : import depuis l'ordinateur ou le téléphone, capture avec la caméra du navigateur, liens YouTube.
- **IA** : Gemini si une clé est configurée, sinon repli automatique sur la tendance (signalé par un badge).
- **Export PDF** : bouton « Exporter en PDF » sur une fiche (le navigateur propose « Enregistrer au format PDF »).
- **Application Windows (WPF)** : `FootTalent/` est la version bureau de Travis, conservée pour mémoire. **L'application à présenter est le site Blazor** (`src/TalentScout.Web`).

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
| nouveau@demo.com | Recruteur à valider (pour montrer la validation par l'admin) |
| ancien@demo.com | Compte désactivé (pour voir le message de refus) |

Le lien « mot de passe oublié » est envoyé par e-mail si un serveur SMTP est configuré (`Smtp:Host`, `Smtp:Port`, `Smtp:User`, `Smtp:Password`, `Smtp:From`). Sinon (démonstration), la page affiche le lien directement.

## IA avec Gemini (facultatif)

Sans clé, la fiche IA utilise le repli sur la tendance. Pour activer Gemini, sans écrire la clé dans le code :

```bash
cd src/TalentScout.Web
dotnet user-secrets set "Gemini:ApiKey" "VOTRE_CLE"
```

## Envoi réel des e-mails (mot de passe oublié)

Sans réglage, l'application est en **mode démo** : le lien de réinitialisation s'affiche à l'écran. Pour envoyer de vrais e-mails, configurez un serveur SMTP (exemple avec Gmail : activer la validation en deux étapes, puis créer un « mot de passe d'application ») sans écrire les identifiants dans le code :

```bash
cd src/TalentScout.Web
dotnet user-secrets set "Smtp:Host" "smtp.gmail.com"
dotnet user-secrets set "Smtp:Port" "587"
dotnet user-secrets set "Smtp:User" "votre.adresse@gmail.com"
dotnet user-secrets set "Smtp:Password" "MOT_DE_PASSE_D_APPLICATION"
dotnet user-secrets set "Smtp:From" "votre.adresse@gmail.com"
```

Dès que `Smtp:Host` est renseigné, le lien n'est plus affiché à l'écran : il part uniquement par e-mail. En cas d'échec d'envoi, l'erreur est écrite dans les journaux et rien n'est affiché (pour ne pas exposer le lien). `Smtp:EnableSsl` vaut `true` par défaut.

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
