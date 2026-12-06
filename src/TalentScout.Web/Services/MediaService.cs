using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using TalentScout.Web.Data;
using TalentScout.Web.Models;

namespace TalentScout.Web.Services;

/// <summary>Un média tel que l'affiche la galerie.</summary>
public sealed record MediaAsset(string Id, string PlayerName, string Title, MediaKind Kind, string Url, DateTimeOffset CreatedAtUtc, bool Signale = false);

public sealed class MediaService(IDbContextFactory<ApplicationDbContext> factory, IWebHostEnvironment environment, NotificationService notifications)
{
    private const long MaxPhotoBytes = 15 * 1024 * 1024;
    private const long MaxVideoBytes = 200 * 1024 * 1024;
    private static readonly Regex YouTubeIdPattern = new("^[A-Za-z0-9_-]{11}$", RegexOptions.Compiled);
    private static readonly HashSet<string> PhotoExtensions = new(StringComparer.OrdinalIgnoreCase) { ".jpg", ".jpeg", ".png", ".webp", ".gif" };
    private static readonly HashSet<string> VideoExtensions = new(StringComparer.OrdinalIgnoreCase) { ".mp4", ".webm" };

    public string WebRoot => environment.WebRootPath;

    private string UploadsDirectory => Path.Combine(environment.WebRootPath, "uploads");

    /// <summary>Joueurs auxquels l'utilisateur peut ajouter ou retirer des médias (admin : tous ; joueur : lui-même ; recruteur : ceux qu'il a créés).</summary>
    public async Task<IReadOnlyList<string>> NomsModifiablesAsync(ClaimsPrincipal user)
    {
        await using var db = await factory.CreateDbContextAsync();
        var joueurs = await db.Joueurs.AsNoTracking().ToListAsync();
        return joueurs.Where(j => Droits.PeutModifier(user, j)).Select(j => $"{j.Prenom} {j.Nom}")
            .OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    /// <summary>Médias visibles : tous pour un recruteur ou un admin, seulement les siens pour un joueur.</summary>
    public async Task<IReadOnlyList<MediaAsset>> GetVisiblesAsync(ClaimsPrincipal user)
    {
        if (!Droits.EstJoueur(user)) return await GetAllAsync();
        await using var db = await factory.CreateDbContextAsync();
        var id = Droits.Id(user);
        var moi = await db.Joueurs.AsNoTracking().Where(j => j.UserId == id).Select(j => (int?)j.Id).FirstOrDefaultAsync();
        return moi is null ? [] : await GetAllAsync(moi);
    }

    public async Task<IReadOnlyList<string>> NomsJoueursAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        var joueurs = await db.Joueurs.AsNoTracking().Select(j => new { j.Prenom, j.Nom }).ToListAsync();
        return joueurs.Select(j => $"{j.Prenom} {j.Nom}").OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    public async Task<IReadOnlyList<MediaAsset>> GetAllAsync(int? joueurId = null)
    {
        await using var db = await factory.CreateDbContextAsync();
        var query = db.Medias.AsNoTracking().Include(m => m.Joueur).AsQueryable();
        if (joueurId is not null) query = query.Where(m => m.JoueurId == joueurId);
        var medias = await query.OrderByDescending(m => m.DateAjout).ThenByDescending(m => m.Id).ToListAsync();
        return medias.Select(ToAsset).ToList();
    }

    public async Task<MediaAsset> AddUploadAsync(string playerName, string? title, string fileName, long fileSize, Stream content, ClaimsPrincipal? user = null)
        => await AddUploadAsync(await TrouverJoueurAsync(playerName), title, fileName, fileSize, content, user);

    public async Task<MediaAsset> AddUploadAsync(int joueurId, string? title, string fileName, long fileSize, Stream content, ClaimsPrincipal? user = null)
        => await AddUploadAsync(await TrouverJoueurAsync(joueurId), title, fileName, fileSize, content, user);

    private async Task<MediaAsset> AddUploadAsync(Joueur joueur, string? title, string fileName, long fileSize, Stream content, ClaimsPrincipal? user)
    {
        ArgumentNullException.ThrowIfNull(content);
        var (kind, extension, _) = ValidateUpload(fileName, fileSize);
        VerifierDroit(user, joueur);

        Directory.CreateDirectory(UploadsDirectory);
        var storedName = $"{Guid.NewGuid():N}{extension.ToLowerInvariant()}";
        var physicalPath = Path.Combine(UploadsDirectory, storedName);
        var saved = false;
        try
        {
            await using (var destination = new FileStream(physicalPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, FileOptions.Asynchronous))
            {
                await content.CopyToAsync(destination);
            }

            var media = await InsertAsync(joueur, kind, NormalizeTitle(title, Path.GetFileNameWithoutExtension(fileName)), $"/uploads/{storedName}");
            saved = true;
            return media;
        }
        finally
        {
            if (!saved && File.Exists(physicalPath)) File.Delete(physicalPath);
        }
    }

    public async Task<MediaAsset> AddYouTubeLinkAsync(string playerName, string? title, string? url, ClaimsPrincipal? user = null)
        => await AddYouTubeLinkAsync(await TrouverJoueurAsync(playerName), title, url, user);

    public async Task<MediaAsset> AddYouTubeLinkAsync(int joueurId, string? title, string? url, ClaimsPrincipal? user = null)
        => await AddYouTubeLinkAsync(await TrouverJoueurAsync(joueurId), title, url, user);

    private async Task<MediaAsset> AddYouTubeLinkAsync(Joueur joueur, string? title, string? url, ClaimsPrincipal? user)
    {
        VerifierDroit(user, joueur);
        if (!TryNormalizeYouTubeUrl(url, out var normalizedUrl))
            throw new ArgumentException("Saisissez un lien YouTube valide (vidéo, Short ou lien youtu.be).");
        return await InsertAsync(joueur, MediaKind.YouTube, NormalizeTitle(title, "Vidéo YouTube"), normalizedUrl);
    }

    /// <summary>Signale un média inapproprié : l'administrateur le verra dans la modération.</summary>
    public async Task SignalerAsync(string id)
    {
        if (!int.TryParse(id, out var mediaId)) return;
        await using var db = await factory.CreateDbContextAsync();
        var media = await db.Medias.FindAsync(mediaId);
        if (media is null) return;
        media.Signale = true;
        await db.SaveChangesAsync();
        await notifications.CreerPourRoleAsync(Roles.Admin, $"Un média a été signalé : « {media.Titre} ».", "admin/moderation");
    }

    /// <summary>Administrateur : le signalement est écarté, le média reste en ligne.</summary>
    public async Task ConserverAsync(string id, ClaimsPrincipal user)
    {
        if (!Droits.EstAdmin(user) || !int.TryParse(id, out var mediaId)) return;
        await using var db = await factory.CreateDbContextAsync();
        var media = await db.Medias.FindAsync(mediaId);
        if (media is null) return;
        media.Signale = false;
        await db.SaveChangesAsync();
    }

    public async Task<IReadOnlyList<MediaAsset>> ListerSignalesAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        var medias = await db.Medias.AsNoTracking().Include(m => m.Joueur).Where(m => m.Signale)
            .OrderByDescending(m => m.DateAjout).ToListAsync();
        return medias.Select(ToAsset).ToList();
    }

    private static void VerifierDroit(ClaimsPrincipal? user, Joueur joueur)
    {
        if (user is not null && !Droits.PeutModifier(user, joueur))
            throw new ArgumentException("Vous ne pouvez pas ajouter de média à ce joueur.");
    }

    public async Task DeleteAsync(string id, ClaimsPrincipal? user = null)
    {
        if (!int.TryParse(id, out var mediaId)) return;
        await using var db = await factory.CreateDbContextAsync();
        var media = await db.Medias.Include(m => m.Joueur).FirstOrDefaultAsync(m => m.Id == mediaId);
        if (media is null) return;
        if (user is not null && (media.Joueur is null || !Droits.PeutModifier(user, media.Joueur))) return;

        db.Medias.Remove(media);
        await db.SaveChangesAsync();

        if (media.Url.StartsWith("/uploads/", StringComparison.Ordinal))
        {
            var fileName = media.Url["/uploads/".Length..];
            if (Path.GetFileName(fileName) != fileName)
                throw new InvalidOperationException("Le chemin du média enregistré est invalide.");
            var physicalPath = Path.Combine(UploadsDirectory, fileName);
            if (File.Exists(physicalPath)) File.Delete(physicalPath);
        }
    }

    public static bool TryNormalizeYouTubeUrl(string? value, out string normalizedUrl)
    {
        normalizedUrl = string.Empty;
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps) return false;

        var host = uri.Host.ToLowerInvariant();
        string? videoId = null;
        if (host is "youtu.be" or "www.youtu.be")
        {
            videoId = uri.AbsolutePath.Trim('/').Split('/').FirstOrDefault();
        }
        else if (host is "youtube.com" or "www.youtube.com" or "m.youtube.com" or "youtube-nocookie.com" or "www.youtube-nocookie.com")
        {
            var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (uri.AbsolutePath.Equals("/watch", StringComparison.OrdinalIgnoreCase))
            {
                videoId = uri.Query.TrimStart('?')
                    .Split('&', StringSplitOptions.RemoveEmptyEntries)
                    .Select(part => part.Split('=', 2))
                    .Where(parts => parts.Length == 2 && parts[0] == "v")
                    .Select(parts => Uri.UnescapeDataString(parts[1]))
                    .FirstOrDefault();
            }
            else if (segments.Length == 2 && segments[0] is "shorts" or "embed" or "live")
            {
                videoId = segments[1];
            }
        }

        if (videoId is null || !YouTubeIdPattern.IsMatch(videoId)) return false;
        normalizedUrl = $"https://www.youtube.com/watch?v={videoId}";
        return true;
    }

    public static (MediaKind Kind, string Extension, long MaxBytes) ValidateUpload(string fileName, long fileSize)
    {
        var extension = Path.GetExtension(fileName);
        var kind = PhotoExtensions.Contains(extension)
            ? MediaKind.Photo
            : VideoExtensions.Contains(extension)
                ? MediaKind.Video
                : throw new ArgumentException("Format non pris en charge. Utilisez JPG, PNG, WEBP, GIF, MP4 ou WEBM.");
        var maxBytes = kind == MediaKind.Photo ? MaxPhotoBytes : MaxVideoBytes;

        if (fileSize <= 0 || fileSize > maxBytes)
        {
            var limit = kind == MediaKind.Photo ? "15 Mo" : "200 Mo";
            throw new ArgumentException($"Le fichier doit peser moins de {limit}.");
        }

        return (kind, extension, maxBytes);
    }

    private async Task<Joueur> TrouverJoueurAsync(int joueurId)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Joueurs.AsNoTracking().FirstOrDefaultAsync(j => j.Id == joueurId)
               ?? throw new ArgumentException("Joueur introuvable.");
    }

    /// <summary>Photo de profil du joueur (JPG, PNG, WEBP ou GIF). Remplace l'ancienne et supprime son fichier.</summary>
    public async Task<string> DefinirPhotoProfilAsync(int joueurId, string fileName, long fileSize, Stream content, ClaimsPrincipal user)
    {
        var (kind, extension, _) = ValidateUpload(fileName, fileSize);
        if (kind != MediaKind.Photo) throw new ArgumentException("La photo de profil doit être une image (JPG, PNG, WEBP ou GIF).");
        await using var db = await factory.CreateDbContextAsync();
        var joueur = await db.Joueurs.FirstOrDefaultAsync(j => j.Id == joueurId) ?? throw new ArgumentException("Joueur introuvable.");
        VerifierDroit(user, joueur);

        Directory.CreateDirectory(UploadsDirectory);
        var storedName = $"profil-{Guid.NewGuid():N}{extension.ToLowerInvariant()}";
        await using (var destination = new FileStream(Path.Combine(UploadsDirectory, storedName), FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, FileOptions.Asynchronous))
            await content.CopyToAsync(destination);

        var ancienne = joueur.PhotoUrl;
        joueur.PhotoUrl = $"/uploads/{storedName}";
        await db.SaveChangesAsync();
        SupprimerFichierProfil(ancienne);
        return joueur.PhotoUrl;
    }

    public async Task SupprimerPhotoProfilAsync(int joueurId, ClaimsPrincipal user)
    {
        await using var db = await factory.CreateDbContextAsync();
        var joueur = await db.Joueurs.FirstOrDefaultAsync(j => j.Id == joueurId) ?? throw new ArgumentException("Joueur introuvable.");
        VerifierDroit(user, joueur);
        var ancienne = joueur.PhotoUrl;
        joueur.PhotoUrl = null;
        await db.SaveChangesAsync();
        SupprimerFichierProfil(ancienne);
    }

    private void SupprimerFichierProfil(string? url)
    {
        if (url is null || !url.StartsWith("/uploads/profil-", StringComparison.Ordinal)) return;
        var nom = url["/uploads/".Length..];
        if (Path.GetFileName(nom) != nom) return;
        var chemin = Path.Combine(UploadsDirectory, nom);
        if (File.Exists(chemin)) File.Delete(chemin);
    }

    private async Task<Joueur> TrouverJoueurAsync(string playerName)
    {
        var nom = playerName?.Trim();
        if (string.IsNullOrWhiteSpace(nom)) throw new ArgumentException("Choisissez le joueur concerné.");

        await using var db = await factory.CreateDbContextAsync();
        var joueurs = await db.Joueurs.AsNoTracking().ToListAsync();
        return joueurs.FirstOrDefault(j => $"{j.Prenom} {j.Nom}".Equals(nom, StringComparison.CurrentCultureIgnoreCase))
               ?? throw new ArgumentException($"Joueur introuvable : « {nom} ».");
    }

    private async Task<MediaAsset> InsertAsync(Joueur joueur, MediaKind kind, string titre, string url)
    {
        await using var db = await factory.CreateDbContextAsync();
        var media = new Media { JoueurId = joueur.Id, Type = kind, Titre = titre, Url = url, DateAjout = DateTime.UtcNow };
        db.Medias.Add(media);
        await db.SaveChangesAsync();
        media.Joueur = joueur;
        return ToAsset(media);
    }

    private static MediaAsset ToAsset(Media m) => new(
        m.Id.ToString(), m.Joueur is null ? "" : $"{m.Joueur.Prenom} {m.Joueur.Nom}", m.Titre, m.Type, m.Url,
        new DateTimeOffset(DateTime.SpecifyKind(m.DateAjout, DateTimeKind.Utc)), m.Signale);

    private static string NormalizeTitle(string? title, string fallback)
    {
        var normalized = string.IsNullOrWhiteSpace(title) ? fallback.Trim() : title.Trim();
        if (normalized.Length > 120) throw new ArgumentException("Le titre ne peut pas dépasser 120 caractères.");
        return normalized;
    }
}
