using TalentScout.Web.Models;
using TalentScout.Web.Services;

namespace TalentScout.Web.Tests;

public class MediaServiceTests
{
    [Theory]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ")]
    [InlineData("https://youtu.be/dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/shorts/dQw4w9WgXcQ")]
    public void YouTube_LiensValides_SontNormalises(string url)
    {
        Assert.True(MediaService.TryNormalizeYouTubeUrl(url, out var normalise));
        Assert.Equal("https://www.youtube.com/watch?v=dQw4w9WgXcQ", normalise);
    }

    [Theory]
    [InlineData("http://www.youtube.com/watch?v=dQw4w9WgXcQ")] // pas en HTTPS
    [InlineData("https://exemple.com/watch?v=dQw4w9WgXcQ")]     // pas YouTube
    [InlineData("https://www.youtube.com/watch?v=trop-court")]  // identifiant invalide
    [InlineData("pas un lien")]
    [InlineData(null)]
    public void YouTube_LiensInvalides_SontRefuses(string? url)
        => Assert.False(MediaService.TryNormalizeYouTubeUrl(url, out _));

    [Theory]
    [InlineData("photo.JPG", MediaKind.Photo)]
    [InlineData("but.png", MediaKind.Photo)]
    [InlineData("match.mp4", MediaKind.Video)]
    [InlineData("match.webm", MediaKind.Video)]
    public void Fichier_FormatsAcceptes(string nom, MediaKind attendu)
        => Assert.Equal(attendu, MediaService.ValidateUpload(nom, 1024).Kind);

    [Fact]
    public void Fichier_FormatInconnu_EstRefuse()
        => Assert.Throws<ArgumentException>(() => MediaService.ValidateUpload("virus.exe", 1024));

    [Fact]
    public void Photo_TropLourde_EstRefusee()
        => Assert.Throws<ArgumentException>(() => MediaService.ValidateUpload("photo.jpg", 16L * 1024 * 1024));

    [Fact]
    public void Video_DeCentMegas_EstAcceptee()
        => Assert.Equal(MediaKind.Video, MediaService.ValidateUpload("match.mp4", 100L * 1024 * 1024).Kind);

    [Fact]
    public void Fichier_Vide_EstRefuse()
        => Assert.Throws<ArgumentException>(() => MediaService.ValidateUpload("photo.jpg", 0));
}
