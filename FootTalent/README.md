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

## Comptes de test (écran de connexion = cartes cliquables)
Karim Diallo (joueur complet), Jules Mbarga / Ibrahim Sow (comparaison de rang), Lucas Ndiaye (3 matchs),
Coach Moussa (recruteur), Recruteuse Awa (isolation des notes/favoris), Recruteur non validé, Admin.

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
