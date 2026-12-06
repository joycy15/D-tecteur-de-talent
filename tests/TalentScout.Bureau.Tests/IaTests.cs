using Microsoft.EntityFrameworkCore;
using TalentScout.Bureau.Core;
using TalentScout.Bureau.Core.Services;

namespace TalentScout.Bureau.Tests;

public class IaTests
{
    private static readonly IaService SansCle = new(new Configuration { GeminiCle = "" });

    [Fact]
    public void La_recherche_simple_comprend_poste_age_et_score()
    {
        var r = IaService.RechercheRepli("Je cherche un milieu de moins de 19 ans avec un score d'au moins 65");
        Assert.Equal("Milieu", r.Poste);
        Assert.Equal(18, r.AgeMax);
        Assert.Equal(65, r.ScoreMin);
        Assert.True(r.Repli);

        var r2 = IaService.RechercheRepli("attaquant rapide entre 17 et 20 ans");
        Assert.Equal(("Attaquant", 17, 20), (r2.Poste, r2.AgeMin, r2.AgeMax));
    }

    [Fact]
    public void La_moderation_repere_les_demandes_d_argent()
    {
        Assert.Contains("élevé", IaService.ModerationRepli("Pour l'essai, envoie 200 € de frais par virement urgent"));
        Assert.Contains("faible", IaService.ModerationRepli("Nous aimerions vous voir à l'entraînement mardi."));
    }

    [Fact]
    public async Task Sans_cle_chaque_role_recoit_une_reponse_de_secours()
    {
        var db = Base.Demo();
        await using var ctx = db();
        var ids = await ctx.Joueurs.OrderBy(j => j.Id).Select(j => j.Id).Take(2).ToListAsync();
        var service = new JoueurService(db);
        var a = (await service.ChargerAsync(ids[0]))!;
        var b = (await service.ChargerAsync(ids[1]))!;

        var conseils = await SansCle.ConseilsJoueurAsync(a);
        Assert.True(conseils.Repli);
        Assert.Contains("Potentiel", conseils.Texte, StringComparison.OrdinalIgnoreCase);
        Assert.True((await SansCle.FicheResumeAsync(a)).Repli);
        Assert.True((await SansCle.ComparerAsync(a, b)).Repli);
        var effectif = await new ClassementService(db).ClassementAsync(
            await ctx.Utilisateurs.SingleAsync(u => u.Email == "admin@demo.com"), new FiltreClassement(a.ClubId));
        Assert.Contains("Meilleur score", (await SansCle.ResumeEffectifAsync("AS Étoile", effectif)).Texte);
        Assert.True((await SansCle.AnalyseModerationAsync("Bonjour", "Test")).Repli);
    }
}
