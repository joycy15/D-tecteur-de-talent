using System.Windows;
using System.Windows.Controls;
using TalentScout.Bureau.Outils;

namespace TalentScout.Bureau.Pages;

public partial class ComptePage : UserControl
{
    public ComptePage()
    {
        InitializeComponent();
        var moi = Services.Moi!;
        Infos.Text = $"Nom : {moi.Nom}\nE-mail : {moi.Email}\nRôle : {moi.Role}\n" +
                     $"Club : {moi.Club?.Nom ?? "—"}\nOrganisation : {moi.Organisation ?? "—"}";
    }

    private async void Changer_Click(object sender, RoutedEventArgs e)
    {
        var erreur = await Services.Auth.ChangerMotDePasseAsync(Services.Moi!.Id, Ancien.Password, Nouveau.Password);
        if (erreur is not null) { Ui.Erreur(erreur); return; }
        Ancien.Clear(); Nouveau.Clear();
        Ui.Info("Mot de passe modifié.");
    }
}
