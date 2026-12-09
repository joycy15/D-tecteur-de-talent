namespace TalentScout.Bureau.Core.Models;

/// <summary>Les 4 rôles de l'application.</summary>
public enum Role { Joueur, Club, Recruteur, Admin }

/// <summary>Compte de connexion (un par personne). Toutes les installations partagent la même base.</summary>
public class Utilisateur
{
    public int Id { get; set; }
    public string Email { get; set; } = "";
    public string Nom { get; set; } = "";
    public string HashMotDePasse { get; set; } = "";
    public Role Role { get; set; }
    /// <summary>Faux = compte désactivé par l'admin : connexion refusée.</summary>
    public bool Actif { get; set; } = true;
    /// <summary>Les comptes club et recruteur doivent être validés par l'admin.</summary>
    public bool Valide { get; set; }
    /// <summary>Club du membre du staff, ou club du recruteur (null = recruteur indépendant).</summary>
    public int? ClubId { get; set; }
    public Club? Club { get; set; }
    /// <summary>Fiche joueur reliée (rôle Joueur).</summary>
    public int? JoueurId { get; set; }
    public Joueur? Joueur { get; set; }
    /// <summary>Structure du recruteur indépendant (agence, école de foot…).</summary>
    public string? Organisation { get; set; }
    /// <summary>Vrai pour un compte joueur créé par son club avec le mot de passe par défaut : il doit le changer à la première connexion.</summary>
    public bool DoitChangerMotDePasse { get; set; }
    public DateTime CreeLe { get; set; } = DateTime.UtcNow;
}

public class Club
{
    public int Id { get; set; }
    public string Nom { get; set; } = "";
    public string Ville { get; set; } = "";
    public string Championnat { get; set; } = "";
    /// <summary>Validé par l'admin : seul un club validé apparaît dans l'application.</summary>
    public bool Valide { get; set; }
    /// <summary>Adversaire saisi à la main (club qui n'utilise pas l'application) : sans compte ni joueurs.</summary>
    public bool HorsAppli { get; set; }
    public DateTime CreeLe { get; set; } = DateTime.UtcNow;
    public List<Joueur> Joueurs { get; set; } = [];
}

public class Joueur
{
    public int Id { get; set; }
    public int? ClubId { get; set; }
    public Club? Club { get; set; }
    public string Prenom { get; set; } = "";
    public string Nom { get; set; } = "";
    public DateOnly DateNaissance { get; set; }
    /// <summary>Gardien, Défenseur, Milieu ou Attaquant.</summary>
    public string Poste { get; set; } = "Milieu";
    public string PiedFort { get; set; } = "Droit";
    public int? TailleCm { get; set; }
    public int? PoidsKg { get; set; }
    public string Nationalite { get; set; } = "";
    public int? NumeroMaillot { get; set; }
    /// <summary>E-mail du joueur : son compte joueur est relié à cette fiche à l'inscription.</summary>
    public string? Email { get; set; }
    /// <summary>Photo stockée dans la base centrale (visible depuis toutes les installations).</summary>
    public byte[]? Photo { get; set; }
    /// <summary>Le club choisit si les recruteurs peuvent voir ce joueur.</summary>
    public bool VisibleRecruteurs { get; set; } = true;
    public DateTime CreeLe { get; set; } = DateTime.UtcNow;

    public List<Participation> Participations { get; set; } = [];
    public List<TestPhysique> Tests { get; set; } = [];

    public string NomComplet => $"{Prenom} {Nom}";
    public string Visibilite => VisibleRecruteurs ? "Visible" : "Masqué";
    public int Age => Services.Classements.Age(DateNaissance, DateOnly.FromDateTime(DateTime.Today));
}

public enum EtatMatch { Prevu, Termine }

/// <summary>Match entre deux clubs : partagé par tous les joueurs qui y ont joué.</summary>
public class Match
{
    public int Id { get; set; }
    public DateOnly Date { get; set; }
    public string Competition { get; set; } = "";
    public string Saison { get; set; } = "";
    public string Lieu { get; set; } = "";
    public int ClubDomicileId { get; set; }
    public Club? ClubDomicile { get; set; }
    public int ClubExterieurId { get; set; }
    public Club? ClubExterieur { get; set; }
    public int ButsDomicile { get; set; }
    public int ButsExterieur { get; set; }
    public EtatMatch Etat { get; set; } = EtatMatch.Termine;
    public string? Notes { get; set; }
    public int? CreeParId { get; set; }
    /// <summary>Match saisi par un joueur indépendant (son club n'utilise pas l'application) : non vérifié par un club.</summary>
    public bool DeclareParJoueur { get; set; }

    public List<Participation> Participations { get; set; } = [];
    public List<EvenementMatch> Evenements { get; set; } = [];
    public List<VideoMatch> Videos { get; set; } = [];

    public string Score => Etat == EtatMatch.Prevu ? "vs" : $"{ButsDomicile} - {ButsExterieur}";
    public string EtatTexte => Etat == EtatMatch.Prevu ? "Programmé" : "Terminé";
    public string Affiche => $"{ClubDomicile?.Nom} {ButsDomicile} - {ButsExterieur} {ClubExterieur?.Nom}";
}

/// <summary>Statistiques d'un joueur dans un match. Pas de ligne = le joueur n'a pas joué.</summary>
public class Participation
{
    public int Id { get; set; }
    public int MatchId { get; set; }
    public Match? Match { get; set; }
    public int JoueurId { get; set; }
    public Joueur? Joueur { get; set; }
    /// <summary>Club pour lequel il a joué ce jour-là.</summary>
    public int ClubId { get; set; }
    public bool Titulaire { get; set; } = true;
    public int Minutes { get; set; }
    public int Buts { get; set; }
    public int PassesDecisives { get; set; }
    public int PassesCles { get; set; }
    public int TaclesGagnes { get; set; }
    public int Interceptions { get; set; }
    public int CartonsJaunes { get; set; }
    public int CartonsRouges { get; set; }
    public string? MotifCartons { get; set; }
    /// <summary>Note du staff sur 10.</summary>
    public double Note { get; set; }
}

public enum TypeEvenement { But, PasseDecisive, CartonJaune, CartonRouge, Remplacement, Blessure }

/// <summary>Ligne de la chronologie d'un match.</summary>
public class EvenementMatch
{
    public int Id { get; set; }
    public int MatchId { get; set; }
    public Match? Match { get; set; }
    public int Minute { get; set; }
    public TypeEvenement Type { get; set; }
    public int ClubId { get; set; }
    public int? JoueurId { get; set; }
    public Joueur? Joueur { get; set; }
    /// <summary>Nom saisi à la main pour un joueur hors application (club adverse qui n'utilise pas l'appli).</summary>
    public string? NomJoueurLibre { get; set; }
    public string NomAffiche => Joueur?.NomComplet ?? (string.IsNullOrWhiteSpace(NomJoueurLibre) ? "—" : NomJoueurLibre);
    /// <summary>Motif d'un carton, détail d'un remplacement…</summary>
    public string? Detail { get; set; }
}

/// <summary>Vidéo d'un match : fichier importé (stocké dans la base) ou lien (YouTube…).</summary>
public class VideoMatch
{
    public int Id { get; set; }
    public int MatchId { get; set; }
    public Match? Match { get; set; }
    public string Titre { get; set; } = "";
    public string? Url { get; set; }
    public string? NomFichier { get; set; }
    public byte[]? Contenu { get; set; }
    public int? AjouteParId { get; set; }
    public DateTime AjouteLe { get; set; } = DateTime.UtcNow;
}

/// <summary>Vidéo ajoutée directement sur la fiche d'un joueur (entraînement, match, compilation…).</summary>
public class VideoJoueur
{
    public int Id { get; set; }
    public int JoueurId { get; set; }
    public Joueur? Joueur { get; set; }
    public string Titre { get; set; } = "";
    /// <summary>Match, Entraînement, Compilation, Autre.</summary>
    public string Genre { get; set; } = "Entraînement";
    public string? Url { get; set; }
    public string? NomFichier { get; set; }
    public byte[]? Contenu { get; set; }
    public int? AjouteParId { get; set; }
    public DateTime AjouteLe { get; set; } = DateTime.UtcNow;
}

/// <summary>Critères mesurés hors match, à une date donnée.</summary>
public enum TypeTest { Vitesse30m, Endurance, Detente, Frappe, Passes, Dribble }

public class TestPhysique
{
    public int Id { get; set; }
    public int JoueurId { get; set; }
    public Joueur? Joueur { get; set; }
    public DateOnly Date { get; set; }
    public TypeTest Type { get; set; }
    public double Valeur { get; set; }
    public string? Commentaire { get; set; }
    /// <summary>Test saisi par le joueur indépendant lui-même : non vérifié par un club.</summary>
    public bool DeclareParJoueur { get; set; }
}

public enum TypeProposition { Essai, Pret, Transfert, Contact }
public enum StatutProposition { EnAttente, Acceptee, Refusee }

/// <summary>Proposition de recrutement envoyée à un joueur par un club ou un recruteur.</summary>
public class Proposition
{
    public int Id { get; set; }
    public int JoueurId { get; set; }
    public Joueur? Joueur { get; set; }
    public int ExpediteurId { get; set; }
    public Utilisateur? Expediteur { get; set; }
    public TypeProposition Type { get; set; }
    public string Message { get; set; } = "";
    public StatutProposition Statut { get; set; }
    public string? Reponse { get; set; }
    public DateTime EnvoyeeLe { get; set; } = DateTime.UtcNow;
    public DateTime? RepondueLe { get; set; }
    /// <summary>Signalée au modérateur par le joueur.</summary>
    public bool Signalee { get; set; }
}

public class Favori
{
    public int Id { get; set; }
    public int RecruteurId { get; set; }
    public int JoueurId { get; set; }
    public Joueur? Joueur { get; set; }
    /// <summary>Note privée du recruteur sur ce joueur.</summary>
    public string? NotePrivee { get; set; }
    public DateTime AjouteLe { get; set; } = DateTime.UtcNow;
}
