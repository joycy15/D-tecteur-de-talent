using System.Windows;
using FootTalent.Infrastructure;
using FootTalent.Models;
using FootTalent.Services;
using FootTalent.UI;

namespace FootTalent.Views;

public partial class ConseilsView : EspacePageBase
{
    public ConseilsView() => InitializeComponent();

    public override string PageTitle => "Mes conseils";

    protected override void OnNoProfile()
    {
        Body.Visibility = Visibility.Collapsed;
        EmptyHost.Content = UiKit.EmptyState("IconPerson", "Profil introuvable",
            "Ton profil joueur n'a pas encore été créé. Demande à un recruteur de t'enregistrer.");
    }

    protected override async Task OnFicheLoadedAsync(PlayerFiche fiche)
    {
        Body.Visibility = Visibility.Visible;
        EmptyHost.Content = null;

        PlayerAdvice advice;
        try
        {
            advice = await AppServices.Advice.GetAdviceAsync(fiche);
        }
        catch
        {
            // Si le fournisseur IA plante : message de secours basé sur les stats (cahier des charges)
            advice = await new TrendAdviceProvider().GetAdviceAsync(fiche);
        }

        SummaryText.Text = advice.Summary;
        SourceChip.Content = advice.FromAi
            ? UiKit.Chip("Conseils générés par l'IA", UiKit.Hex("#1D4ED8"), UiKit.Hex("#E3ECFF"))
            : UiKit.Chip("Conseils automatiques basés sur tes statistiques", UiKit.Hex("#475467"), UiKit.Hex("#EEF1F4"));

        StrengthsHost.Content = UiKit.BulletList(advice.Strengths, UiKit.Hex("#12805C"), "Rien à signaler pour l'instant.");
        WeaknessHost.Content = UiKit.BulletList(advice.Weaknesses, UiKit.Hex("#E8A400"), "Rien à signaler pour l'instant.");
    }
}
