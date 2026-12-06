# FootTalent — Module MEMBRE 2 (version WPF native)

Application **100 % C# / WPF** (XAML + C#) : plus de Blazor, de HTML/CSS ni de WebView2.
Interface de type « application de scouting » : menu latéral sombre, cartes joueurs, jauge de score,
courbe d'évolution dessinée en C#, tableaux stylés, boutons et pastilles colorées.

## Lancer
1. Windows + SDK .NET 8 (`dotnet --version`).
2. Dans le dossier : `dotnet restore` puis `dotnet run` (ou F5 dans Visual Studio).
3. La base SQLite et les photos sont créées dans `%LocalAppData%\FootTalent\` (données de test automatiques).
   Pour repartir de zéro : supprimer ce dossier.

.NET 9/10 : changer `TargetFramework` dans `FootTalent.csproj` (`net9.0-windows`…) et la version du paquet EF Core Sqlite.

## Comptes de test (écran de connexion = cartes cliquables)
Karim Diallo (joueur complet), Jules Mbarga / Ibrahim Sow (comparaison de rang), Lucas Ndiaye (3 matchs),
Coach Moussa (recruteur), Recruteuse Awa (isolation des notes/favoris), Recruteur non validé, Admin.

## Organisation
```
App.xaml(.cs)            démarrage, thème, gestion des erreurs
MainWindow.xaml(.cs)     menu latéral selon le rôle, barre du haut, navigation (Retour)
Themes/Theme.xaml        palette, icônes vectorielles, styles (boutons, champs, tableaux, cartes)
Infrastructure/          AppServices (remplace l'injection Blazor), chemins, fabrique SQLite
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
