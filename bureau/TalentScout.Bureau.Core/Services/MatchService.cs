using Microsoft.EntityFrameworkCore;
using TalentScout.Bureau.Core.Data;
using TalentScout.Bureau.Core.Models;

namespace TalentScout.Bureau.Core.Services;

public sealed record FiltreMatchs(string? Competition = null, string? Saison = null, int? ClubId = null,
    DateOnly? Du = null, DateOnly? Au = null, EtatMatch? Etat = null, Utilisateur? MesMatchs = null);

/// <summary>Une ligne du tableau « comparaison des équipes ».</summary>
public sealed record LigneComparaison(string Statistique, double Domicile, double Exterieur);

public sealed record InfoVideo(int Id, string Titre, string? Url, string? NomFichier, DateTime AjouteLe, string Match = "", int MatchId = 0,
    string Genre = "Match", bool DuJoueur = false)
{
    /// <summary>D'où vient la vidéo : le match (date et affiche) ou la fiche du joueur.</summary>
    public string Origine => DuJoueur ? "Ajoutée sur la fiche" : Match;
    public string Source => Url ?? $"Fichier : {NomFichier}";
}

public sealed class MatchService(Func<AppDbContext> db)
{
    public const int TailleMaxVideo = 200 * 1024 * 1024;

    public async Task<List<Match>> ListeAsync(FiltreMatchs f)
    {
        await using var ctx = db();
        var q = ctx.Matchs.Include(m => m.ClubDomicile).Include(m => m.ClubExterieur).AsQueryable();
        if (!string.IsNullOrWhiteSpace(f.Competition)) q = q.Where(m => m.Competition == f.Competition);
        if (!string.IsNullOrWhiteSpace(f.Saison)) q = q.Where(m => m.Saison == f.Saison);
        if (f.ClubId is not null) q = q.Where(m => m.ClubDomicileId == f.ClubId || m.ClubExterieurId == f.ClubId);
        if (f.Du is not null) q = q.Where(m => m.Date >= f.Du);
        if (f.Au is not null) q = q.Where(m => m.Date <= f.Au);
        if (f.Etat is not null) q = q.Where(m => m.Etat == f.Etat);
        if (f.MesMatchs is { } moi) // joueur indépendant : les matchs qu'il a déclarés ou joués
            q = q.Where(m => m.CreeParId == moi.Id || m.Participations.Any(p => p.JoueurId == moi.JoueurId));
        return await q.OrderByDescending(m => m.Date).ToListAsync();
    }

    /// <summary>Valeurs proposées dans les filtres (compétitions et saisons existantes).</summary>
    public async Task<(List<string> Competitions, List<string> Saisons)> ValeursFiltresAsync()
    {
        await using var ctx = db();
        return (await ctx.Matchs.Select(m => m.Competition).Distinct().OrderBy(c => c).ToListAsync(),
                await ctx.Matchs.Select(m => m.Saison).Distinct().OrderByDescending(s => s).ToListAsync());
    }

    public async Task<Match?> ChargerAsync(int id)
    {
        await using var ctx = db();
        return await ctx.Matchs.Include(m => m.ClubDomicile).Include(m => m.ClubExterieur)
            .Include(m => m.Participations).ThenInclude(p => p.Joueur)
            .Include(m => m.Evenements).ThenInclude(e => e.Joueur)
            .AsSplitQuery().FirstOrDefaultAsync(m => m.Id == id);
    }

    public async Task<Resultat<Match>> EnregistrerAsync(Match m, Utilisateur moi)
    {
        if (m.ClubDomicileId == 0 || m.ClubExterieurId == 0) return Resultat<Match>.Echec("Choisis les deux équipes.");
        if (m.ClubDomicileId == m.ClubExterieurId) return Resultat<Match>.Echec("Un match oppose deux équipes différentes.");
        if (string.IsNullOrWhiteSpace(m.Competition)) return Resultat<Match>.Echec("La compétition est obligatoire.");
        if (m.ButsDomicile < 0 || m.ButsExterieur < 0) return Resultat<Match>.Echec("Le score ne peut pas être négatif.");
        if (m.Id == 0) m.CreeParId = moi.Id;
        if (!Droits.PeutModifierMatch(moi, m)) return Resultat<Match>.Echec("Ton club doit être l'un des deux clubs du match.");
        await using var ctx = db();
        if (Droits.EstJoueurIndependant(moi))
        {
            // Son équipe (équipe 1) est un club hors application : un club de l'appli saisit lui-même ses matchs.
            var equipe = await ctx.Clubs.FindAsync(m.ClubDomicileId);
            if (equipe is not { HorsAppli: true })
                return Resultat<Match>.Echec("Ton équipe utilise déjà l'application : c'est elle qui saisit ses matchs. Demande-lui de t'inscrire.");
            m.DeclareParJoueur = true;
        }
        if (m.Id == 0)
        {
            ctx.Matchs.Add(m);
        }
        else
        {
            var existant = await ctx.Matchs.FindAsync(m.Id);
            if (existant is null || !Droits.PeutModifierMatch(moi, existant)) return Resultat<Match>.Echec("Modification refusée.");
            ctx.Entry(existant).CurrentValues.SetValues(m);
        }
        await ctx.SaveChangesAsync();
        return Resultat<Match>.Reussite(m);
    }

    /// <summary>Retrouve un club par son nom, ou crée un adversaire « hors application » (validé, sans compte).</summary>
    public async Task<Club> ClubAdversaireAsync(string nom)
    {
        nom = nom.Trim();
        await using var ctx = db();
        var existant = await ctx.Clubs.FirstOrDefaultAsync(c => c.Nom.ToLower() == nom.ToLower());
        if (existant is not null) return existant;
        var club = new Club { Nom = nom, Valide = true, HorsAppli = true };
        ctx.Clubs.Add(club);
        await ctx.SaveChangesAsync();
        return club;
    }

    public async Task<string?> SupprimerAsync(int id, Utilisateur moi)
    {
        await using var ctx = db();
        var m = await ctx.Matchs.FindAsync(id);
        if (m is null) return "Match introuvable.";
        if (!Droits.PeutModifierMatch(moi, m)) return "Suppression refusée.";
        ctx.Matchs.Remove(m);
        await ctx.SaveChangesAsync();
        return null;
    }

    // ----- Feuille de match : un joueur n'a une ligne que s'il a joué -----

    /// <summary>Le staff saisit pour son club, et aussi pour l'adversaire s'il est hors application (personne d'autre ne le fera).</summary>
    public static bool PeutSaisirPour(Utilisateur moi, Match m, int clubId) =>
        (clubId == m.ClubDomicileId || clubId == m.ClubExterieurId) &&
        (Droits.EstStaffDuClub(moi, clubId) || (EstHorsAppli(m, clubId) && Droits.PeutModifierMatch(moi, m)));

    public static bool EstHorsAppli(Match m, int clubId) =>
        (clubId == m.ClubDomicileId ? m.ClubDomicile : clubId == m.ClubExterieurId ? m.ClubExterieur : null)?.HorsAppli == true;

    public async Task<string?> EnregistrerParticipationAsync(Participation p, Utilisateur moi)
    {
        await using var ctx = db();
        var m = await ctx.Matchs.Include(x => x.ClubDomicile).Include(x => x.ClubExterieur).FirstOrDefaultAsync(x => x.Id == p.MatchId);
        var j = await ctx.Joueurs.FindAsync(p.JoueurId);
        if (m is null || j is null) return "Match ou joueur introuvable.";
        if (Droits.EstJoueurIndependant(moi))
        {
            // Le joueur indépendant ne remplit que sa propre ligne, pour son équipe (équipe 1).
            if (j.Id != moi.JoueurId) return "Tu ne peux remplir que ta propre ligne.";
            p.ClubId = m.ClubDomicileId;
        }
        else if (j.ClubId is null) return "Ce joueur n'a pas de club.";
        else p.ClubId = j.ClubId.Value;
        if (!PeutSaisirPour(moi, m, p.ClubId)) return "Tu ne peux saisir que les joueurs de ton club, pour un match de ton club.";
        if (p.Minutes is < 1 or > 130) return "Les minutes jouées doivent être entre 1 et 130 (sinon, le joueur n'a pas joué).";
        if (p.Note is < 0 or > 10) return "La note est sur 10.";
        if (new[] { p.PassesCles, p.TaclesGagnes, p.Interceptions }.Any(x => x < 0)) return "Les statistiques ne peuvent pas être négatives.";

        // Buts, passes décisives et cartons viennent de la chronologie : on ne les écrase jamais ici.
        var existante = await ctx.Participations.FirstOrDefaultAsync(x => x.MatchId == p.MatchId && x.JoueurId == p.JoueurId);
        if (existante is null)
        {
            p.Id = 0; p.Buts = p.PassesDecisives = p.CartonsJaunes = p.CartonsRouges = 0; p.MotifCartons = null;
            ctx.Participations.Add(p);
        }
        else
        {
            existante.Titulaire = p.Titulaire; existante.Minutes = p.Minutes; existante.Note = p.Note;
            existante.PassesCles = p.PassesCles; existante.TaclesGagnes = p.TaclesGagnes; existante.Interceptions = p.Interceptions;
        }
        await ctx.SaveChangesAsync();
        return null;
    }

    /// <summary>« N'a pas joué » : on retire la ligne, le match disparaît de ses matchs.</summary>
    public async Task<string?> RetirerParticipationAsync(int participationId, Utilisateur moi)
    {
        await using var ctx = db();
        var p = await ctx.Participations.Include(x => x.Match).FirstOrDefaultAsync(x => x.Id == participationId);
        if (p is null) return "Ligne introuvable.";
        if (!PeutSaisirPour(moi, p.Match!, p.ClubId)) return "Modification refusée.";
        // Ses événements disparaissent avec lui (et ses buts du score).
        foreach (var e in ctx.Evenements.Where(e => e.MatchId == p.MatchId && e.JoueurId == p.JoueurId).ToList())
        {
            Appliquer(p.Match!, null, e, -1);
            ctx.Evenements.Remove(e);
        }
        ctx.Participations.Remove(p);
        await ctx.SaveChangesAsync();
        return null;
    }

    // ----- Chronologie -----

    /// <summary>
    /// Ajoute un événement. But, passe décisive et cartons mettent aussi à jour la ligne du joueur
    /// (et le score pour un but) : la chronologie et les statistiques restent cohérentes.
    /// </summary>
    public async Task<string?> AjouterEvenementAsync(EvenementMatch e, Utilisateur moi)
    {
        await using var ctx = db();
        var m = await ctx.Matchs.Include(x => x.ClubDomicile).Include(x => x.ClubExterieur).FirstOrDefaultAsync(x => x.Id == e.MatchId);
        if (m is null) return "Match introuvable.";
        if (e.Minute is < 0 or > 130) return "Minute invalide.";
        Participation? p = null;
        if (e.JoueurId is not null)
        {
            p = await ctx.Participations.FirstOrDefaultAsync(x => x.MatchId == e.MatchId && x.JoueurId == e.JoueurId);
            if (p is null) return "Ajoute d'abord ce joueur dans la feuille de match (il doit avoir joué).";
            e.ClubId = p.ClubId;
        }
        else if (!string.IsNullOrWhiteSpace(e.NomJoueurLibre)) e.NomJoueurLibre = e.NomJoueurLibre.Trim();
        else if (e.Type != TypeEvenement.Remplacement) return "Choisis le joueur concerné ou écris son nom.";
        if (!PeutSaisirPour(moi, m, e.ClubId)) return "Tu ne peux saisir que les événements de ton club.";
        if (e.Type is TypeEvenement.CartonJaune or TypeEvenement.CartonRouge && string.IsNullOrWhiteSpace(e.Detail))
            return "Indique le motif du carton.";

        Appliquer(m, p, e, +1);
        ctx.Evenements.Add(e);
        await ctx.SaveChangesAsync();
        return null;
    }

    public async Task<string?> SupprimerEvenementAsync(int evenementId, Utilisateur moi)
    {
        await using var ctx = db();
        var e = await ctx.Evenements.FindAsync(evenementId);
        if (e is null) return "Événement introuvable.";
        var m = await ctx.Matchs.Include(x => x.ClubDomicile).Include(x => x.ClubExterieur).FirstAsync(x => x.Id == e.MatchId);
        if (!PeutSaisirPour(moi, m, e.ClubId)) return "Modification refusée.";
        var p = e.JoueurId is null ? null
            : await ctx.Participations.FirstOrDefaultAsync(x => x.MatchId == e.MatchId && x.JoueurId == e.JoueurId);
        Appliquer(m, p, e, -1);
        ctx.Evenements.Remove(e);
        await ctx.SaveChangesAsync();
        return null;
    }

    private static void Appliquer(Match m, Participation? p, EvenementMatch e, int sens)
    {
        switch (e.Type)
        {
            case TypeEvenement.But:
                if (e.ClubId == m.ClubDomicileId) m.ButsDomicile = Math.Max(0, m.ButsDomicile + sens);
                else m.ButsExterieur = Math.Max(0, m.ButsExterieur + sens);
                if (p is not null) p.Buts = Math.Max(0, p.Buts + sens);
                break;
            case TypeEvenement.PasseDecisive when p is not null:
                p.PassesDecisives = Math.Max(0, p.PassesDecisives + sens);
                break;
            case TypeEvenement.CartonJaune when p is not null:
                p.CartonsJaunes = Math.Max(0, p.CartonsJaunes + sens);
                if (sens > 0) p.MotifCartons = e.Detail;
                break;
            case TypeEvenement.CartonRouge when p is not null:
                p.CartonsRouges = Math.Max(0, p.CartonsRouges + sens);
                if (sens > 0) p.MotifCartons = e.Detail;
                break;
        }
    }

    // ----- Comparaison des équipes -----

    public static List<LigneComparaison> Comparer(Match m)
    {
        var dom = m.Participations.Where(p => p.ClubId == m.ClubDomicileId).ToList();
        var ext = m.Participations.Where(p => p.ClubId == m.ClubExterieurId).ToList();
        LigneComparaison L(string nom, Func<List<Participation>, double> f) => new(nom, f(dom), f(ext));
        return
        [
            new("Buts", m.ButsDomicile, m.ButsExterieur),
            L("Passes décisives", x => x.Sum(p => p.PassesDecisives)),
            L("Passes clés", x => x.Sum(p => p.PassesCles)),
            L("Tacles gagnés", x => x.Sum(p => p.TaclesGagnes)),
            L("Interceptions", x => x.Sum(p => p.Interceptions)),
            L("Cartons jaunes", x => x.Sum(p => p.CartonsJaunes)),
            L("Cartons rouges", x => x.Sum(p => p.CartonsRouges)),
            L("Note moyenne", x => x.Count == 0 ? 0 : Math.Round(x.Average(p => p.Note), 1)),
            L("Joueurs utilisés", x => x.Count),
        ];
    }

    // ----- Vidéos (lien ou fichier importé) -----

    public async Task<List<InfoVideo>> VideosAsync(int matchId)
    {
        await using var ctx = db();
        return await ctx.Videos.Where(v => v.MatchId == matchId).OrderBy(v => v.AjouteLe)
            .Select(v => new InfoVideo(v.Id, v.Titre, v.Url, v.NomFichier, v.AjouteLe)).ToListAsync();
    }

    /// <summary>Accepte « youtube.com/… » ou « www… » sans https:// ; renvoie null si ce n'est pas un lien web.</summary>
    public static string? NormaliserLien(string? lien)
    {
        lien = lien?.Trim();
        if (string.IsNullOrEmpty(lien)) return null;
        if (!lien.Contains("://")) lien = "https://" + lien;
        return Uri.TryCreate(lien, UriKind.Absolute, out var uri) && (uri.Scheme == "https" || uri.Scheme == "http") && uri.Host.Contains('.')
            ? uri.ToString() : null;
    }

    /// <summary>Vidéos des matchs où le joueur a joué : les recruteurs voient son jeu depuis sa fiche.</summary>
    public async Task<List<InfoVideo>> VideosDuJoueurAsync(int joueurId)
    {
        await using var ctx = db();
        var matchs = ctx.Participations.Where(p => p.JoueurId == joueurId).Select(p => p.MatchId);
        var videos = await ctx.Videos.Where(v => matchs.Contains(v.MatchId))
            .Select(v => new { v.Id, v.Titre, v.Url, v.NomFichier, v.AjouteLe, v.MatchId, v.Match!.Date, Dom = v.Match.ClubDomicile!.Nom, Ext = v.Match.ClubExterieur!.Nom })
            .ToListAsync();
        return videos.OrderByDescending(v => v.Date)
            .Select(v => new InfoVideo(v.Id, v.Titre, v.Url, v.NomFichier, v.AjouteLe, $"{v.Date:dd/MM/yyyy} · {v.Dom} - {v.Ext}", v.MatchId)).ToList();
    }

    /// <summary>Toutes les vidéos d'un joueur : celles ajoutées sur sa fiche puis celles des matchs où il a joué.</summary>
    public async Task<List<InfoVideo>> ToutesVideosDuJoueurAsync(int joueurId)
    {
        await using var ctx = db();
        var propres = await ctx.VideosJoueurs.Where(v => v.JoueurId == joueurId).OrderByDescending(v => v.AjouteLe)
            .Select(v => new InfoVideo(v.Id, v.Titre, v.Url, v.NomFichier, v.AjouteLe, "", 0, v.Genre, true)).ToListAsync();
        return propres.Concat(await VideosDuJoueurAsync(joueurId)).ToList();
    }

    /// <summary>Le staff du club du joueur, ou le joueur lui-même, ajoute des vidéos sur sa fiche.</summary>
    public static bool PeutGererVideosJoueur(Utilisateur moi, Joueur j) => Droits.EstStaffDuClub(moi, j.ClubId) || moi.JoueurId == j.Id;

    public static readonly string[] GenresVideo = ["Entraînement", "Match", "Compilation", "Autre"];

    public async Task<string?> AjouterVideoJoueurAsync(VideoJoueur v, Utilisateur moi)
    {
        if (v.Contenu is null)
        {
            if (string.IsNullOrWhiteSpace(v.Url)) return "Colle un lien (YouTube, Drive…) ou importe un fichier vidéo.";
            v.Url = NormaliserLien(v.Url);
            if (v.Url is null) return "Ce lien n'est pas valide. Exemple : https://www.youtube.com/watch?v=…";
        }
        else if (v.Contenu.Length == 0) return "Le fichier vidéo est vide.";
        else if (v.Contenu.Length > TailleMaxVideo) return "La vidéo dépasse 200 Mo : mets-la sur YouTube et colle le lien.";
        if (string.IsNullOrWhiteSpace(v.Titre)) v.Titre = v.NomFichier ?? v.Genre;
        if (!GenresVideo.Contains(v.Genre)) v.Genre = "Autre";
        try
        {
            await using var ctx = db();
            var j = await ctx.Joueurs.FindAsync(v.JoueurId);
            if (j is null) return "Joueur introuvable.";
            if (!PeutGererVideosJoueur(moi, j)) return "Seuls le joueur et le staff de son club peuvent ajouter une vidéo sur sa fiche.";
            if (ctx.Database.IsRelational()) ctx.Database.SetCommandTimeout(TimeSpan.FromMinutes(10));
            v.AjouteParId = moi.Id; v.Joueur = null; v.AjouteLe = DateTime.UtcNow;
            ctx.VideosJoueurs.Add(v);
            await ctx.SaveChangesAsync();
            return null;
        }
        catch (Exception ex) { return "La vidéo n'a pas pu être enregistrée : " + (ex.InnerException?.Message ?? ex.Message); }
    }

    public async Task<string?> SupprimerVideoJoueurAsync(int id, Utilisateur moi)
    {
        await using var ctx = db();
        var v = await ctx.VideosJoueurs.Include(x => x.Joueur).FirstOrDefaultAsync(x => x.Id == id);
        if (v is null) return "Vidéo introuvable.";
        if (!PeutGererVideosJoueur(moi, v.Joueur!) && moi.Role != Role.Admin) return "Suppression refusée.";
        ctx.VideosJoueurs.Remove(v);
        await ctx.SaveChangesAsync();
        return null;
    }

    public async Task<(string? NomFichier, byte[]? Contenu)> ContenuVideoJoueurAsync(int id)
    {
        await using var ctx = db();
        var v = await ctx.VideosJoueurs.Where(x => x.Id == id).Select(x => new { x.NomFichier, x.Contenu }).FirstOrDefaultAsync();
        return (v?.NomFichier, v?.Contenu);
    }

    public async Task<string?> AjouterVideoAsync(VideoMatch v, Utilisateur moi)
    {
        if (v.Contenu is null)
        {
            if (string.IsNullOrWhiteSpace(v.Url)) return "Colle un lien (YouTube, Drive…) ou importe un fichier vidéo.";
            v.Url = NormaliserLien(v.Url);
            if (v.Url is null) return "Ce lien n'est pas valide. Exemple : https://www.youtube.com/watch?v=…";
        }
        else if (v.Contenu.Length == 0) return "Le fichier vidéo est vide.";
        else if (v.Contenu.Length > TailleMaxVideo) return "La vidéo dépasse 200 Mo : mets-la sur YouTube et colle le lien.";
        if (string.IsNullOrWhiteSpace(v.Titre)) v.Titre = v.NomFichier ?? "Vidéo du match";
        try
        {
            await using var ctx = db();
            var m = await ctx.Matchs.FindAsync(v.MatchId);
            if (m is null) return "Enregistre d'abord le match.";
            if (!Droits.PeutModifierMatch(moi, m)) return "Seuls les clubs du match (ou l'admin) peuvent ajouter une vidéo.";
            if (ctx.Database.IsRelational()) ctx.Database.SetCommandTimeout(TimeSpan.FromMinutes(10)); // gros fichiers
            v.AjouteParId = moi.Id;
            v.Match = null;
            ctx.Videos.Add(v);
            await ctx.SaveChangesAsync();
            return null;
        }
        catch (Exception ex)
        {
            return "La vidéo n'a pas pu être enregistrée dans la base : " + (ex.InnerException?.Message ?? ex.Message);
        }
    }

    public async Task<(string? NomFichier, byte[]? Contenu)> ContenuVideoAsync(int videoId)
    {
        await using var ctx = db();
        var v = await ctx.Videos.Where(x => x.Id == videoId).Select(x => new { x.NomFichier, x.Contenu }).FirstOrDefaultAsync();
        return (v?.NomFichier, v?.Contenu);
    }

    public async Task<string?> SupprimerVideoAsync(int videoId, Utilisateur moi)
    {
        await using var ctx = db();
        var v = await ctx.Videos.Include(x => x.Match).FirstOrDefaultAsync(x => x.Id == videoId);
        if (v is null) return "Vidéo introuvable.";
        if (!Droits.PeutModifierMatch(moi, v.Match!)) return "Suppression refusée.";
        ctx.Videos.Remove(v);
        await ctx.SaveChangesAsync();
        return null;
    }
}
