# FootTalent — Module MEMBRE 2 (version WPF native)

Application **100 % C# / WPF** (XAML + C#) : plus de Blazor, de HTML/CSS ni de WebView2.
Interface de type « application de scouting » : menu latéral sombre, cartes joueurs, jauge de score,
courbe d'évolution dessinée en C#, tableaux stylés, boutons et pastilles colorées.

## Lancer
1. Windows + SDK .NET 10 (`dotnet --version`) et PostgreSQL démarré (le même que pour le site).
2. Créer la base une fois (pgAdmin ou psql) : `CREATE DATABASE foottalent OWNER talentscout;`
   (l'utilisateur `talentscout` / mot de passe `talentscout` est celui du site).
   Autre connexion : variable d'environnement `FOOTTALENT_DB`
   (ex. `Host=localhost;Port=5432;Database=foottalent;Username=...;Password=...`).
3. Dans le dossier : `dotnet run` (ou F5 dans Visual Studio). Les tables et les données de test sont créées au premier lancement.
   Pour repartir de zéro : `DROP DATABASE foottalent;` puis la recréer.
   Les photos de profil sont dans `%LocalAppData%\FootTalent\uploads`.

## Connexion
Écran de connexion avec **e-mail + mot de passe**, **mot de passe oublié** (code à 6 chiffres valable 15 minutes)
et **création de compte** (un recruteur doit être validé par un administrateur).
- Un compte **désactivé** par l'administrateur ne peut plus se connecter (message clair) ; s'il est déjà connecté,
  il est déconnecté automatiquement dans les 20 secondes avec un message.
- L'admin gère les comptes dans le menu **Utilisateurs** (désactiver / réactiver / valider un recruteur).
- Le code de réinitialisation est envoyé par e-mail si un serveur SMTP est configuré (variables `FOOTTALENT_SMTP_HOST`,
  `FOOTTALENT_SMTP_PORT`, `FOOTTALENT_SMTP_USER`, `FOOTTALENT_SMTP_PASSWORD`, `FOOTTALENT_SMTP_FROM`).
  Sinon (démonstration), le code s'affiche à l'écran.
- Les mots de passe sont hachés (PBKDF2), jamais stockés en clair.

**Si tu as déjà lancé l'ancienne version**, recrée la base (les colonnes ont changé) :
`DROP DATABASE foottalent;` puis `CREATE DATABASE foottalent OWNER talentscout;`.

## Administrateur et IA
- L'**administrateur a accès à tout** : il peut faire tout ce que fait un recruteur (créer et modifier des joueurs, favoris, notes, contacts),
  plus gérer les comptes, donner ou retirer le badge « vérifié » et supprimer un joueur (depuis la fiche).
- **IA (bibliothèque `src/TalentScout.Ai`)** : bouton « Générer la fiche IA » sur la fiche d'un joueur (recruteurs et admin :
  points forts, points faibles, points à vérifier en essai, prévision) ; l'écran « Mes conseils » du joueur utilise aussi l'IA.
  Clé Gemini : variable d'environnement `FOOTTALENT_GEMINI_KEY`. Sans clé (ou si l'IA ne répond pas), un message de repli
  calculé sur la tendance est affiché et signalé.

## Comptes de test (mot de passe : `Foot2026!`)
`admin@foot.test` (admin), `coach@foot.test` et `awa@foot.test` (recruteurs), `nouveau@foot.test` (recruteur non validé),
`joueur1@foot.test` à `joueur4@foot.test` (joueurs), `ancien@foot.test` (compte désactivé, pour tester le message).

## Organisation
```
App.xaml(.cs)            démarrage, thème, gestion des erreurs
MainWindow.xaml(.cs)     menu latéral selon le rôle, barre du haut, navigation (Retour)
Themes/Theme.xaml        palette, icônes vectorielles, styles (boutons, champs, tableaux, cartes)
Infrastructure/          AppServices (remplace l'injection Blazor), chemins, fabrique PostgreSQL
UI/                      UiKit (outils), PageBase, ScoreChart, ScoreGauge, lignes d'affichage, contrôles réutilisables
Views/Joueurs/           ListeView (cartes/tableau + filtres), FicheView, EditionView
Views/Espace/            Profil, Stats, Évolution, Niveau, Conseils, Demandes
Views/Recruteur/         Favoris, Contacts
Models/ Data/ Services/  INCHANGÉS (règles métier, score, rang, droits, contact…) sauf CurrentUser.cs
```
Les règles du cahier des charges (score = moyenne des 5 derniers matchs × 10, tendance, rang par poste/âge,
notes privées par recruteur, favoris uniques, accès joueur limité à sa fiche, contact refusé si recruteur non validé,
conseils de secours si l'IA échoue) sont toujours dans les services.

## Fusion avec les autres membres
- Membre 1 : sa connexion remplace `LoginView` ; il appelle `AppServices.SignIn(user)`.
- Membre 5 (IA) : changer la ligne `Advice = new TrendAdviceProvider();` dans `Infrastructure/AppServices.cs`.
- Membres 3/4 : leurs tables remplacent les stubs de `Models/SharedModels.cs`, comme avant.
