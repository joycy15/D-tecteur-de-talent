namespace DetecteurTalent.Models;

public enum MediaKind
{
    Photo,
    Video,
    YouTube
}

public sealed record MediaAsset(
    string Id,
    string PlayerName,
    string Title,
    MediaKind Kind,
    string Url,
    DateTimeOffset CreatedAtUtc);
