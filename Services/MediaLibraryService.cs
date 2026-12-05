using System.Globalization;
using System.Text.RegularExpressions;
using DetecteurTalent.Models;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Data.Sqlite;

namespace DetecteurTalent.Services;

public sealed class MediaLibraryService(IWebHostEnvironment environment)
{
    private const long MaxPhotoBytes = 15 * 1024 * 1024;
    private const long MaxVideoBytes = 200 * 1024 * 1024;
    private static readonly Regex YouTubeIdPattern = new("^[A-Za-z0-9_-]{11}$", RegexOptions.Compiled);
    private static readonly HashSet<string> PhotoExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp", ".gif"
    };
    private static readonly HashSet<string> VideoExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp4", ".webm"
    };

    private readonly string _databasePath = Path.Combine(environment.ContentRootPath, "App_Data", "media.db");
    private readonly string _uploadsDirectory = Path.Combine(environment.WebRootPath, "uploads");

    public async Task InitializeAsync()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_databasePath)!);
        Directory.CreateDirectory(_uploadsDirectory);

        await using var connection = CreateConnection();
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS MediaAssets (
                Id TEXT NOT NULL PRIMARY KEY,
                PlayerName TEXT NOT NULL,
                Title TEXT NOT NULL,
                Kind TEXT NOT NULL CHECK (Kind IN ('Photo', 'Video', 'YouTube')),
                Url TEXT NOT NULL,
                CreatedAtUtc TEXT NOT NULL
            );
            """;
        await command.ExecuteNonQueryAsync();
    }

    public async Task<IReadOnlyList<MediaAsset>> GetAllAsync()
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT Id, PlayerName, Title, Kind, Url, CreatedAtUtc
            FROM MediaAssets
            ORDER BY CreatedAtUtc DESC, Id DESC;
            """;

        var assets = new List<MediaAsset>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            assets.Add(new MediaAsset(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetString(2),
                Enum.Parse<MediaKind>(reader.GetString(3)),
                reader.GetString(4),
                DateTimeOffset.Parse(reader.GetString(5), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)));
        }

        return assets;
    }

    public async Task<MediaAsset> AddUploadAsync(string playerName, string? title, IBrowserFile file)
    {
        ArgumentNullException.ThrowIfNull(file);
        var (kind, extension, maxBytes) = ValidateUpload(file.Name, file.Size);
        await using var source = file.OpenReadStream(maxBytes);
        return await StoreUploadAsync(playerName, title, Path.GetFileNameWithoutExtension(file.Name), kind, extension, source);
    }

    public async Task<MediaAsset> AddCapturedUploadAsync(
        string playerName,
        string? title,
        string fileName,
        long fileSize,
        Stream content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var (kind, extension, _) = ValidateUpload(fileName, fileSize);
        return await StoreUploadAsync(playerName, title, Path.GetFileNameWithoutExtension(fileName), kind, extension, content);
    }

    private async Task<MediaAsset> StoreUploadAsync(
        string playerName,
        string? title,
        string fallbackTitle,
        MediaKind kind,
        string extension,
        Stream source)
    {
        playerName = ValidatePlayerName(playerName);
        var id = Guid.NewGuid().ToString("N");
        var fileName = $"{id}{extension.ToLowerInvariant()}";
        var physicalPath = Path.Combine(_uploadsDirectory, fileName);
        var media = new MediaAsset(
            id,
            playerName,
            NormalizeTitle(title, fallbackTitle),
            kind,
            $"/uploads/{fileName}",
            DateTimeOffset.UtcNow);
        var saved = false;

        try
        {
            await using (var destination = new FileStream(
                physicalPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 81920,
                FileOptions.Asynchronous))
            {
                await source.CopyToAsync(destination);
            }

            await InsertAsync(media);
            saved = true;
            return media;
        }
        finally
        {
            if (!saved && File.Exists(physicalPath))
            {
                File.Delete(physicalPath);
            }
        }
    }

    public async Task<MediaAsset> AddYouTubeLinkAsync(string playerName, string? title, string? url)
    {
        playerName = ValidatePlayerName(playerName);
        if (!TryNormalizeYouTubeUrl(url, out var normalizedUrl))
        {
            throw new ArgumentException("Saisissez un lien YouTube valide (vidéo, Short ou lien youtu.be).");
        }

        var media = new MediaAsset(
            Guid.NewGuid().ToString("N"),
            playerName,
            NormalizeTitle(title, "Vidéo YouTube"),
            MediaKind.YouTube,
            normalizedUrl,
            DateTimeOffset.UtcNow);
        await InsertAsync(media);
        return media;
    }

    public async Task DeleteAsync(string id)
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync();

        string? url;
        await using (var findCommand = connection.CreateCommand())
        {
            findCommand.CommandText = "SELECT Url FROM MediaAssets WHERE Id = $id;";
            findCommand.Parameters.AddWithValue("$id", id);
            url = await findCommand.ExecuteScalarAsync() as string;
        }

        if (url is null)
        {
            return;
        }

        await using (var deleteCommand = connection.CreateCommand())
        {
            deleteCommand.CommandText = "DELETE FROM MediaAssets WHERE Id = $id;";
            deleteCommand.Parameters.AddWithValue("$id", id);
            await deleteCommand.ExecuteNonQueryAsync();
        }

        if (url.StartsWith("/uploads/", StringComparison.Ordinal))
        {
            var fileName = url["/uploads/".Length..];
            if (Path.GetFileName(fileName) != fileName)
            {
                throw new InvalidOperationException("Le chemin du média enregistré est invalide.");
            }

            var physicalPath = Path.Combine(_uploadsDirectory, fileName);
            if (File.Exists(physicalPath))
            {
                File.Delete(physicalPath);
            }
        }
    }

    public static bool TryNormalizeYouTubeUrl(string? value, out string normalizedUrl)
    {
        normalizedUrl = string.Empty;
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps)
        {
            return false;
        }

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

        if (videoId is null || !YouTubeIdPattern.IsMatch(videoId))
        {
            return false;
        }

        normalizedUrl = $"https://www.youtube.com/watch?v={videoId}";
        return true;
    }

    private static (MediaKind Kind, string Extension, long MaxBytes) ValidateUpload(string fileName, long fileSize)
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

    private async Task InsertAsync(MediaAsset media)
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO MediaAssets (Id, PlayerName, Title, Kind, Url, CreatedAtUtc)
            VALUES ($id, $playerName, $title, $kind, $url, $createdAtUtc);
            """;
        command.Parameters.AddWithValue("$id", media.Id);
        command.Parameters.AddWithValue("$playerName", media.PlayerName);
        command.Parameters.AddWithValue("$title", media.Title);
        command.Parameters.AddWithValue("$kind", media.Kind.ToString());
        command.Parameters.AddWithValue("$url", media.Url);
        command.Parameters.AddWithValue("$createdAtUtc", media.CreatedAtUtc.ToString("O", CultureInfo.InvariantCulture));
        await command.ExecuteNonQueryAsync();
    }

    private SqliteConnection CreateConnection() =>
        new(new SqliteConnectionStringBuilder { DataSource = _databasePath }.ToString());

    private static string ValidatePlayerName(string playerName)
    {
        var normalized = playerName?.Trim();
        if (string.IsNullOrWhiteSpace(normalized) || normalized.Length > 80)
        {
            throw new ArgumentException("Indiquez le nom du joueur (80 caractères maximum).");
        }

        return normalized;
    }

    private static string NormalizeTitle(string? title, string fallback)
    {
        var normalized = string.IsNullOrWhiteSpace(title) ? fallback.Trim() : title.Trim();
        if (normalized.Length > 120)
        {
            throw new ArgumentException("Le titre ne peut pas dépasser 120 caractères.");
        }

        return normalized;
    }
}
