using System.Windows;
using System.Windows.Controls;
using TalentScout.Bureau.Core.Models;
using TalentScout.Bureau.Core.Services;
using TalentScout.Bureau.Outils;

namespace TalentScout.Bureau.Pages;

public sealed record ChoixJoueur(int Id, string Libelle);
public sealed record LigneComparaisonJoueurs(string Critere, string A, string B, string Avantage);

/// <summary>Évaluation côte à côte de deux joueurs : score, statistiques, tests physiques et courbes.</summary>
public partial class ComparaisonPage : UserControl
{
    private readonly Utilisateur _moi = Services.Moi!;
    protected Joueur? A, B;

    private readonly Courbe CourbeNotes = new();

    public ComparaisonPage()
    {
        InitializeComponent();
        ZoneCourbeNotes.Content = CourbeNotes;
        var bouton = new Button { Content = "✨ Commentaire IA", Margin = new Thickness(0, 18, 0, 0) };
        bouton.Click += async (_, _) =>
        {
            if (A is null || B is null) { Ui.Erreur("Choisis deux joueurs à comparer."); return; }
            if (A.Id == B.Id) { Ui.Erreur("Choisis deux joueurs différents."); return; }
            TexteIa.Text = "L'IA réfléchit…";
            CarteIa.Visibility = Visibility.Visible;
            try
            {
                var r = await Ui.AvecAttente(() => Services.Ia.ComparerAsync(A, B));
                TexteIa.Text = r.Texte + "\n\n" + (r.Repli ? Services.Ia.NoteRepli : "(Généré par l'IA : à vérifier avec les données.)");
            }
            catch (Exception ex) { TexteIa.Text = "La comparaison IA a échoué : " + ex.Message; }
        };
        ZoneIa.Children.Add(bouton);
        Loaded += async (_, _) =>
        {
            if (JoueurA.ItemsSource is not null) return;
            var joueurs = (await Services.Joueurs.ListeAsync(_moi, new FiltreJoueurs()))
                .Select(j => new ChoixJoueur(j.Id, $"{j.NomComplet} ({j.Club?.Nom ?? "sans club"})")).ToList();
            JoueurA.ItemsSource = joueurs; JoueurB.ItemsSource = joueurs;
            if (joueurs.Count >= 2) { JoueurA.SelectedIndex = 0; JoueurB.SelectedIndex = 1; }
        };
    }

    private async void Comparer(object sender, SelectionChangedEventArgs e)
    {
        if (JoueurA.SelectedItem is not ChoixJoueur ca || JoueurB.SelectedItem is not ChoixJoueur cb) return;
        A = await Services.Joueurs.ChargerAsync(ca.Id);
        B = await Services.Joueurs.ChargerAsync(cb.Id);
        if (A is null || B is null) return;
        var sa = Classements.Calculer(A);
        var sb = Classements.Calculer(B);
        var lignes = new List<LigneComparaisonJoueurs>
        {
            new("Club", A.Club?.Nom ?? "—", B.Club?.Nom ?? "—", ""),
            new("Poste / âge", $"{A.Poste}, {A.Age} ans", $"{B.Poste}, {B.Age} ans", ""),
            Ligne("Score talent /100", sa.Talent, sb.Talent),
            Ligne("Score des matchs /100", sa.Matchs, sb.Matchs),
            Ligne("Tests physiques /100", sa.Tests, sb.Tests),
            Ligne("Note moyenne /10", sa.NoteMoyenne, sb.NoteMoyenne),
            Ligne("Matchs joués", sa.NbMatchs, sb.NbMatchs),
            Ligne("Buts", sa.Buts, sb.Buts),
            Ligne("Passes décisives", sa.Passes, sb.Passes),
        };
        foreach (var c in CriteresTests.Tous)
        {
            double? Dernier(Joueur j) => j.Tests.Where(t => t.Type == c.Type).OrderBy(t => t.Date).LastOrDefault() is { } t ? t.Valeur : null;
            var (va, vb) = (Dernier(A), Dernier(B));
            lignes.Add(Ligne($"{c.Libelle} ({c.Unite})", va, vb, c.PlusPetitEstMieux));
        }
        Grille.ItemsSource = lignes;
        CourbeNotes.Afficher([
            new Serie(A.NomComplet, Classements.CourbeNotes(A).Select(p => p with { Valeur = p.Valeur * 10 }).ToList(), Ui.Pinceau("Rouge")),
            new Serie(B.NomComplet, Classements.CourbeNotes(B).Select(p => p with { Valeur = p.Valeur * 10 }).ToList(), Ui.Pinceau("Bleu")),
        ], 0, 100);
        CarteIa.Visibility = Visibility.Collapsed;
    }

    private LigneComparaisonJoueurs Ligne(string critere, double? a, double? b, bool plusPetitEstMieux = false)
    {
        var avantage = a is null || b is null || Math.Abs(a.Value - b.Value) < 0.001 ? "="
            : (a < b) == plusPetitEstMieux ? "◀ " + A!.Prenom : B!.Prenom + " ▶";
        return new(critere, a?.ToString("0.##") ?? "—", b?.ToString("0.##") ?? "—", avantage);
    }
}
