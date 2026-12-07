using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using TalentScout.Bureau.Core.Models;

namespace TalentScout.Bureau.Core.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Utilisateur> Utilisateurs => Set<Utilisateur>();
    public DbSet<Club> Clubs => Set<Club>();
    public DbSet<Joueur> Joueurs => Set<Joueur>();
    public DbSet<Match> Matchs => Set<Match>();
    public DbSet<Participation> Participations => Set<Participation>();
    public DbSet<EvenementMatch> Evenements => Set<EvenementMatch>();
    public DbSet<VideoMatch> Videos => Set<VideoMatch>();
    public DbSet<VideoJoueur> VideosJoueurs => Set<VideoJoueur>();
    public DbSet<TestPhysique> Tests => Set<TestPhysique>();
    public DbSet<Proposition> Propositions => Set<Proposition>();
    public DbSet<Favori> Favoris => Set<Favori>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Utilisateur>().HasIndex(u => u.Email).IsUnique();
        b.Entity<Utilisateur>().Property(u => u.Role).HasConversion<string>();
        b.Entity<Club>().HasIndex(c => c.Nom).IsUnique();
        b.Entity<Match>().HasOne(m => m.ClubDomicile).WithMany().HasForeignKey(m => m.ClubDomicileId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Match>().HasOne(m => m.ClubExterieur).WithMany().HasForeignKey(m => m.ClubExterieurId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Match>().Property(m => m.Etat).HasConversion<string>();
        b.Entity<Participation>().HasIndex(p => new { p.MatchId, p.JoueurId }).IsUnique();
        b.Entity<EvenementMatch>().Property(e => e.Type).HasConversion<string>();
        b.Entity<TestPhysique>().Property(t => t.Type).HasConversion<string>();
        b.Entity<Proposition>().Property(p => p.Type).HasConversion<string>();
        b.Entity<Proposition>().Property(p => p.Statut).HasConversion<string>();
        b.Entity<Favori>().HasIndex(f => new { f.RecruteurId, f.JoueurId }).IsUnique();
    }
}

/// <summary>Utilisé par « dotnet ef » pour générer les migrations.</summary>
public class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(Configuration.Charger().ChaineConnexion).Options);
}
