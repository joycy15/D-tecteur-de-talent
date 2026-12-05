# Détecteur de talents football — Module MEMBRE 2

Ta part : **fiche joueur, espace joueur (stats, évolution, niveau, conseils), favoris, notes privées, demande de contact.**
Le projet tourne **seul** (avec de fausses données) pour que tu puisses tout tester sans attendre les autres.

## 1. Lancer le projet (5 minutes)

C'est une **application WPF** : au lancement, une fenêtre s'ouvre et affiche le site (WebView2 = moteur Edge).
Le serveur Blazor démarre tout seul en arrière-plan sur un port libre ; fermer la fenêtre l'arrête.

1. **Windows uniquement.** Installe le SDK .NET 8 ou plus récent (`dotnet --version`).
   Le « WebView2 Runtime » est déjà là si tu as Edge (Windows 10/11) ; sinon il est gratuit sur le site de Microsoft.
2. Dézippe, ouvre un terminal dans le dossier, puis :
   ```
   dotnet restore
   dotnet run
   ```
   (ou ouvre le dossier dans Visual Studio et appuie sur F5)
3. La fenêtre s'ouvre ; la base `foottalent.db` est créée toute seule avec des données de test.
   Boutons : Accueil, Actualiser, Ouvrir dans le navigateur.
4. Si ton SDK est .NET 9/10 : change `TargetFramework` dans `FootTalent.csproj`
   (`net9.0-windows` / `net10.0-windows`) et la version du paquet EF Core Sqlite (9.x / 10.x).
   Si WebView2 est absent, le site s'ouvre dans ton navigateur à la place.

## 2. Comptes de test (page d'accueil)

| Compte | Rôle | Pour tester |
|---|---|---|
| Karim Diallo | Joueur | espace joueur complet (8 matchs, 1 demande de contact en attente) |
| Jules Mbarga, Ibrahim Sow | Joueur | comparer le rang entre milieux de moins de 17 ans |
| Lucas Ndiaye | Joueur | seulement 3 matchs → « pas assez de matchs » |
| Coach Moussa | Recruteur | favoris, note privée, demande de contact |
| Recruteuse Awa | Recruteur | vérifier que SES notes/favoris sont vides (isolation) |
| Recruteur non validé | Recruteur | « Demander un contact » doit être refusé |
| Admin | Admin | voir toutes les fiches |

## 3. Plan de test (à refaire avant la démo)

- [ ] Recruteur : « + Nouveau joueur » → formulaire (validations, photo) → fiche créée
- [ ] Recruteur : fiche → ajouter/retirer des favoris → page Favoris
- [ ] Recruteur : écrire une note, recharger, la retrouver ; se connecter en Awa → elle ne la voit pas
- [ ] Recruteur : « Demander un contact » → 2e clic refusé (déjà en attente) → visible dans « Mes demandes »
- [ ] Joueur (Karim) : Mon profil, Mes stats, Mon évolution (courbe), Mon niveau, Mes conseils
- [ ] Joueur : Demandes de contact → Accepter → le recruteur voit « Accepté »
- [ ] Joueur essaie d'ouvrir `/joueur/5` (fiche d'un autre) → accès refusé
- [ ] Joueur essaie d'ouvrir `/recruteur/favoris` → accès refusé

## 4. Où est quoi

```
Models/          Player, Favorite, PrivateNote, ContactRequest (TOI) + AppUser, MatchGame, MediaItem (stubs des autres)
Data/            AppDbContext + DbSeeder (données de test)
Services/        PlayerService, FavoriteService, NoteService, ContactService, ScoreCalculator, PlayerAdviceProvider
Program.cs, MainWindow.xaml(.cs)   Fenêtre WPF + démarrage du serveur (WebHostLauncher.cs)
Components/Pages/Joueurs/    Fiche (/joueur/{id}), Edition (/joueur/nouveau et /joueur/{id}/modifier), Liste (temporaire)
Components/Pages/Espace/     Profil, Stats, Evolution, Niveau, Conseils, Demandes
Components/Pages/Recruteur/  Favoris, Contacts
Components/Shared/           ScoreChart (courbe SVG), TrendBadge, PlayerInfo, MediaGallery
```

## 5. Règles du cahier des charges respectées

- Score = moyenne des 5 derniers matchs × 10 ; tendance = 3 derniers matchs vs précédents (`ScoreCalculator`).
- « Mon niveau » : rang parmi même poste + même tranche d'âge (< 15, < 17, < 19, < 21, 21+) → « 3e sur 25 milieux de moins de 17 ans ».
- Notes privées filtrées par recruteur ; favoris uniques par (recruteur, joueur).
- Un joueur ne voit que SA fiche ; un recruteur n'édite que les joueurs qu'il a créés.
- « Demander un contact » refusé si le compte recruteur n'est pas validé (lien avec l'admin du membre 1).
- Conseils : si l'IA ne répond pas → message de secours basé sur les stats (`TrendAdviceProvider`).

## 6. FUSION avec les autres membres (à faire ensemble)

| Avec | Ce qu'il faut |
|---|---|
| **Membre 1** (BDD, login, admin) | Son `AppDbContext` remplace le mien : ajoute-y mes 3 `DbSet` (Favorites, PrivateNotes, ContactRequests) et les `HasIndex` de `OnModelCreating`. Son login doit mettre dans le cookie les claims `NameIdentifier` (= Id utilisateur), `Name` et `Role` (`Joueur`/`Recruteur`/`Admin`). Supprime alors `/dev-login`, `/dev-logout` et la page `Home`. Il garde `AppUser.IsValidated` pour les recruteurs. |
| **Membre 3** (médias) | Sa table `MediaItem` remplace mon stub (champs utilisés : `PlayerId`, `Kind`, `Url`, `Title`, `IsHidden`). Ma fiche affiche déjà la galerie. |
| **Membre 4** (matchs/score) | Ses tables `MatchGame` / `PlayerMatchStat` remplacent mes stubs. Il doit utiliser la MÊME règle de score (copie `ScoreCalculator`) pour que le classement et ma fiche donnent les mêmes chiffres. Sa recherche remplace ma `Liste` temporaire. |
| **Membre 5** (IA) | Il implémente `IPlayerAdviceProvider` et change UNE ligne dans `Program.cs` (`AddScoped<IPlayerAdviceProvider, ...>`). Ma page « Mes conseils » l'utilise déjà. |

## 7. Pour la soutenance (ce que tu dois savoir expliquer)

- Pourquoi `IDbContextFactory` : en Blazor Server, un même DbContext partagé provoque des erreurs de concurrence.
- Pourquoi les notes privées sont toujours filtrées par `RecruiterId` côté service (sécurité, pas seulement côté affichage).
- Comment le rang est calculé (`PlayerService.GetLevelAsync`).
- Pourquoi `IPlayerAdviceProvider` : découpler mon module de l'IA du membre 5.
