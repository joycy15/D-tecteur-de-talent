using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using TalentScout.Web.Models;

namespace TalentScout.Web.Data;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<Joueur> Joueurs => Set<Joueur>();
    public DbSet<Match> Matchs => Set<Match>();
    public DbSet<PerformanceMatch> Performances => Set<PerformanceMatch>();
    public DbSet<Media> Medias => Set<Media>();
    public DbSet<Favori> Favoris => Set<Favori>();
    public DbSet<NotePrivee> Notes => Set<NotePrivee>();
    public DbSet<DemandeContact> Demandes => Set<DemandeContact>();
    public DbSet<Notification> Notifications => Set<Notification>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.Entity<Joueur>().HasIndex(j => j.Poste);
        builder.Entity<Notification>().HasIndex(n => new { n.UserId, n.Lue });
        builder.Entity<Favori>().HasIndex(f => new { f.RecruteurId, f.JoueurId }).IsUnique();
        builder.Entity<NotePrivee>().HasIndex(n => new { n.RecruteurId, n.JoueurId }).IsUnique();
    }
}
