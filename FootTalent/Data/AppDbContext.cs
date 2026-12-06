using FootTalent.Models;
using Microsoft.EntityFrameworkCore;

namespace FootTalent.Data;

// Version minimale pour faire tourner le module seul.
// À la fusion : le membre 1 garde SON AppDbContext, et tu y ajoutes simplement tes 3 DbSet
// (Favorites, PrivateNotes, ContactRequests) + les 3 lignes HasIndex de OnModelCreating.
public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    // --- Membre 1
    public DbSet<AppUser> Users => Set<AppUser>();

    // --- Membre 2 (toi)
    public DbSet<Player> Players => Set<Player>();
    public DbSet<Favorite> Favorites => Set<Favorite>();
    public DbSet<PrivateNote> PrivateNotes => Set<PrivateNote>();
    public DbSet<ContactRequest> ContactRequests => Set<ContactRequest>();

    // --- Membre 3
    public DbSet<MediaItem> MediaItems => Set<MediaItem>();

    // --- Membre 4
    public DbSet<MatchGame> Matches => Set<MatchGame>();
    public DbSet<PlayerMatchStat> PlayerStats => Set<PlayerMatchStat>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Favorite>().HasIndex(f => new { f.RecruiterId, f.PlayerId }).IsUnique();
        b.Entity<PrivateNote>().HasIndex(n => new { n.RecruiterId, n.PlayerId }).IsUnique();
        b.Entity<Player>().HasIndex(p => p.UserId);
    }
}
