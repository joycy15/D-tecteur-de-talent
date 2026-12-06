using System.Windows;
using System.Windows.Controls;
using TalentScout.Bureau.Core.Models;
using TalentScout.Bureau.Core.Services;
using TalentScout.Bureau.Fenetres;
using TalentScout.Bureau.Outils;

namespace TalentScout.Bureau.Pages;

public sealed record LigneMatchJoueur(int MatchId, DateOnly Date, string Affiche, string Competition, int Minutes, int Buts, int Passes, string Cartons, double Note);
public sealed record LigneTest(int Id, DateOnly Date, string Libelle, string Resultat, double Note, string? Commentaire);

/// <summary>Fiche d'un joueur : identité, matchs joués, tests physiques (puis score, classements, courbes).</summary>
public partial class FicheJoueurPage : UserControl
{
    private readonly int _id;
    private Joueur? _joueur;
    private readonly Utilisateur _moi = Services.Moi!;

    public static void Ouvrir(int joueurId) =>
        MainWindow.Courante?.Afficher("Fiche joueur", "Statistiques, tests physiques et évolution", new FicheJoueurPage(joueurId));

    public FicheJoueurPage(int joueurId)
    {
        InitializeComponent();
        _id = joueurId;
        TypeTest.ItemsSource = CriteresTests.Tous;
        TypeTest.SelectedIndex = 0;
        DateTest.SelectedDate = DateTime.Today;
        Loaded += async (_, _) => await ChargerAsync();
    }

    private async Task ChargerAsync()
    {
        _joueur = await Services.Joueurs.ChargerAsync(_id);
        if (_joueur is null || !Droits.PeutVoirJoueur(_moi, _joueur)) { Content = new TextBlock { Text = "Fiche non disponible." }; return; }
        var j = _joueur;
        var modifiable = Droits.PeutModifierJoueur(_moi, j);
        Photo.Content = Ui.Avatar(j.Photo, j.NomComplet, 96);
        NomJoueur.Text = j.NomComplet + (j.NumeroMaillot is { } n ? $"  #{n}" : "");
        Ligne1.Text = $"{j.Poste} · {j.Age} ans · {j.Club?.Nom ?? "Sans club"}";
        Ligne2.Text = $"Pied {j.PiedFort.ToLower()}" + (j.TailleCm is { } t ? $" · {t} cm" : "") + (j.PoidsKg is { } p ? $" · {p} kg" : "")
                      + (string.IsNullOrEmpty(j.Nationalite) ? "" : $" · {j.Nationalite}");
        Badges.Children.Clear();
        if (!j.VisibleRecruteurs) Badges.Children.Add(Badge("Masqué aux recruteurs", "RougeClair", "Rouge"));
        Actions.Visibility = modifiable ? Visibility.Visible : Visibility.Collapsed;
        SaisieTest.Visibility = modifiable ? Visibility.Visible : Visibility.Collapsed;

        GrilleMatchs.ItemsSource = j.Participations.OrderByDescending(x => x.Match!.Date).Select(x => new LigneMatchJoueur(
            x.MatchId, x.Match!.Date, x.Match.Affiche, x.Match.Competition, x.Minutes, x.Buts, x.PassesDecisives,
            x.CartonsJaunes + x.CartonsRouges == 0 ? "" : $"{x.CartonsJaunes} J / {x.CartonsRouges} R — {x.MotifCartons}", x.Note)).ToList();
        GrilleTests.ItemsSource = j.Tests.OrderByDescending(x => x.Date).ThenBy(x => x.Type).Select(x =>
        {
            var c = CriteresTests.De(x.Type);
            return new LigneTest(x.Id, x.Date, c.Libelle, $"{x.Valeur} {c.Unite}", c.Note(x.Valeur), x.Commentaire);
        }).ToList();
        await ApresChargementAsync(j);
    }

    /// <summary>Complété aux étapes suivantes (score, classements, courbes, propositions).</summary>
    private Task ApresChargementAsync(Joueur j) => Task.CompletedTask;

    private static Border Badge(string texte, string fond, string couleur) => new()
    {
        Background = Ui.Pinceau(fond), CornerRadius = new CornerRadius(8), Padding = new Thickness(8, 3, 8, 3), Margin = new Thickness(0, 0, 6, 0),
        Child = new TextBlock { Text = texte, Foreground = Ui.Pinceau(couleur), FontSize = 12, FontWeight = FontWeights.SemiBold },
    };

    private void TypeTest_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (TypeTest.SelectedItem is CritereTest c && UniteTest is not null)
            UniteTest.Content = $"Valeur ({c.Unite}{(c.PlusPetitEstMieux ? ", plus bas = mieux" : "")})";
    }

    private async void AjouterTest_Click(object sender, RoutedEventArgs e)
    {
        if (!double.TryParse(ValeurTest.Text.Replace('.', ','), out var valeur) &&
            !double.TryParse(ValeurTest.Text, System.Globalization.CultureInfo.InvariantCulture, out valeur))
        { Ui.Erreur("Saisis une valeur numérique (ex. 4,35)."); return; }
        var test = new TestPhysique
        {
            JoueurId = _id, Type = ((CritereTest)TypeTest.SelectedItem).Type, Valeur = valeur,
            Date = DateOnly.FromDateTime(DateTest.SelectedDate ?? DateTime.Today), Commentaire = CommentaireTest.Text,
        };
        if (await Services.Joueurs.AjouterTestAsync(test, _moi) is { } erreur) { Ui.Erreur(erreur); return; }
        ValeurTest.Clear(); CommentaireTest.Clear();
        await ChargerAsync();
    }

    private async void SupprimerTest_Click(object sender, RoutedEventArgs e)
    {
        if (GrilleTests.SelectedItem is not LigneTest t) { Ui.Erreur("Sélectionne un test."); return; }
        if (await Services.Joueurs.SupprimerTestAsync(t.Id, _moi) is { } erreur) Ui.Erreur(erreur);
        await ChargerAsync();
    }

    private async void Modifier_Click(object sender, RoutedEventArgs e)
    {
        if (_joueur is null) return;
        var fenetre = new JoueurEditionWindow(_joueur) { Owner = Window.GetWindow(this) };
        fenetre.ShowDialog();
        await ChargerAsync(); // recharge aussi après « Annuler » pour effacer les changements non enregistrés
    }

    private async void Supprimer_Click(object sender, RoutedEventArgs e)
    {
        if (_joueur is null || !Ui.Confirmer($"Supprimer {_joueur.NomComplet} et toutes ses statistiques ?")) return;
        if (await Services.Joueurs.SupprimerAsync(_id, _moi) is { } erreur) { Ui.Erreur(erreur); return; }
        MainWindow.Courante?.Afficher("Joueurs", "", new JoueursPage(_moi.Role == Role.Club));
    }
}
