# Détecteur de talents football

Application Blazor de démonstration, centrée sur la tâche du membre 3 : gérer les photos et vidéos des joueurs, ajouter des liens YouTube et consulter une galerie filtrable. L'interface est en français, avec un thème sombre et rose.

## Lancer l'application

Installez le SDK .NET 11, puis exécutez :

```powershell
dotnet run
```

Au premier démarrage, l'application crée `App_Data/media.db` et le dossier `wwwroot/uploads`. Les médias envoyés sont enregistrés dans ce dossier ; la base SQLite ne conserve que leur adresse et leurs informations de galerie.

Dans **Ajouter un média**, indiquez le nom du joueur, puis importez un fichier, prenez une photo/enregistrez une vidéo depuis l'onglet **Depuis la caméra**, ou collez un lien YouTube. Le navigateur demandera l'autorisation d'accéder à la caméra. Les médias peuvent ensuite être recherchés, filtrés par joueur ou par type, et supprimés depuis la galerie.

Formats acceptés : JPG, PNG, WEBP et GIF (15 Mo maximum), MP4 et WEBM (200 Mo maximum). Les liens YouTube HTTPS de vidéos, Shorts et `youtu.be` sont acceptés.

L'accès caméra fonctionne sur `localhost` ou en HTTPS. Depuis un téléphone, l'URL de développement `http://localhost` ne fonctionne que sur le téléphone lui-même ; pour accéder à l'application depuis un autre appareil, configurez le site en HTTPS.