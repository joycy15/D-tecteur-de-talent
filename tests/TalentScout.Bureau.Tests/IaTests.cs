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

public class RechercheTests
{
    [Theory]
    [InlineData("un jeune ailier prometteur", "Attaquant", null, 19, 65.0)]
    [InlineData("latéral de 17 ans", "Défenseur", 17, 17, null)]
    [InlineData("meilleur numéro 10 U19", "Milieu", null, 18, 75.0)]
    public void Le_repli_comprend_les_recherches_courantes(string demande, string poste, int? min, int? max, double? score)
    {
        var r = IaService.RechercheRepli(demande);
        Assert.Equal((poste, min, max, score), (r.Poste, r.AgeMin, r.AgeMax, r.ScoreMin));
    }
}

public class ModeleGeminiTests
{
    [Fact]
    public void On_choisit_un_modele_flash_stable_et_recent()
    {
        string[] noms = ["gemini-2.0-flash", "gemini-3-flash", "gemini-3-flash-preview", "gemini-3-flash-lite", "gemini-3-pro", "gemini-2.5-flash-image", "text-embedding-004"];
        Assert.Equal("gemini-3-flash", IaService.ChoisirModele(noms));
        Assert.Equal("gemini-3-pro", IaService.ChoisirModele(["gemini-3-pro", "text-embedding-004"]));
    }
}

public class AssistantTests
{
    private static async Task<(AssistantService A, TalentScout.Bureau.Core.Models.Utilisateur Club, TalentScout.Bureau.Core.Models.Utilisateur Joueur)> PreparerAsync()
    {
        var db = Base.Demo();
        await using var ctx = db();
        var club = await ctx.Utilisateurs.Include(u => u.Club).SingleAsync(u => u.Email == "club@demo.com");
        var joueur = await ctx.Utilisateurs.SingleAsync(u => u.Email == "joueur@demo.com");
        var ia = new IaService(new TalentScout.Bureau.Core.Configuration());
        return (new AssistantService(ia, new JoueurService(db), new MatchService(db), new ClassementService(db)), club, joueur);
    }

    [Fact]
    public async Task Sans_cle_l_assistant_propose_une_composition_et_des_conseils()
    {
        var (a, club, joueur) = await PreparerAsync();
        var compo = await a.RepondreAsync(club, [], "Propose une composition pour samedi");
        Assert.True(compo.Repli);
        Assert.Contains("4-3-3", compo.Texte);
        Assert.Contains("Paramètres", compo.Texte);
        var conseils = await a.RepondreAsync(joueur, [], "Quelles méthodes de travail pour m'améliorer ?");
        Assert.Contains("conseils", conseils.Texte);
        Assert.Contains("EFFECTIF", await a.ContexteAsync(club));
        Assert.StartsWith("Salut", (await a.RepondreAsync(club, [], "helooo")).Texte);
        Assert.StartsWith("Ça va", (await a.RepondreAsync(club, [], "ca va??")).Texte);
    }
}

public class GeminiHttpTests
{
    /// <summary>Faux serveur Gemini ; une réponse null = le serveur ne répond jamais (jusqu'à l'annulation).</summary>
    private sealed class Faux(Func<HttpRequestMessage, string, HttpResponseMessage?> repondre) : HttpMessageHandler
    {
        public List<string> Appels { get; } = [];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken c)
        {
            var corps = r.Content is null ? "" : await r.Content.ReadAsStringAsync(c);
            Appels.Add(r.RequestUri!.ToString() + " " + corps);
            if (repondre(r, corps) is { } reponse) return reponse;
            await Task.Delay(Timeout.Infinite, c);
            throw new OperationCanceledException(c);
        }
    }

    private static HttpResponseMessage Json(int code, string texte) =>
        new((System.Net.HttpStatusCode)code) { Content = new StringContent(texte) };

    private static IaService Ia(Faux f, string modele = "gemini-x-flash") => new(new Configuration { GeminiCle = "cle", GeminiModele = modele }, new HttpClient(f));

    [Fact]
    public async Task Le_streaming_assemble_les_morceaux_sans_les_pensees()
    {
        var f = new Faux((_, _) => Json(200,
            "data: {\"candidates\":[{\"content\":{\"parts\":[{\"text\":\"je pense\",\"thought\":true},{\"text\":\"Bon\"}]}}]}\n\n" +
            "data: {\"candidates\":[{\"content\":{\"parts\":[{\"text\":\"jour !\"}]}}]}\n\n"));
        var morceaux = new List<string>();
        var r = await Ia(f).DemanderAsync(null, [("user", "salut")], morceau: morceaux.Add);
        Assert.Equal("Bonjour !", r);
        Assert.Equal(["Bon", "jour !"], morceaux);
        Assert.Contains("streamGenerateContent", f.Appels[0]);
        Assert.Contains("thinkingLevel", f.Appels[0]);
    }

    [Fact]
    public async Task Un_modele_qui_refuse_le_reglage_de_reflexion_est_rappele_sans()
    {
        var f = new Faux((_, corps) => corps.Contains("thinkingLevel")
            ? Json(400, "{\"error\":{\"message\":\"thinking level is not supported\"}}")
            : Json(200, "{\"candidates\":[{\"content\":{\"parts\":[{\"text\":\"OK\"}]}}]}"));
        Assert.Equal("OK", await Ia(f, "gemini-sans-reflexion").DemanderAsync(null, [("user", "test")]));
        Assert.Equal(3, f.Appels.Count);                       // minimal, puis low, puis sans réglage
        Assert.Contains("\"minimal\"", f.Appels[0]);
        Assert.Contains("\"low\"", f.Appels[1]);
    }

    [Fact]
    public async Task Un_silence_trop_long_bascule_sur_un_modele_leger_et_est_note_au_journal()
    {
        IaService.DelaiReponse = TimeSpan.FromMilliseconds(300);
        IaService.FichierJournal = Path.Combine(Path.GetTempPath(), $"ia-{Guid.NewGuid():N}.log");
        try
        {
            var f = new Faux((r, _) =>
            {
                if (r.Method == HttpMethod.Get) return Json(200, "{\"models\":[{\"name\":\"models/gemini-9-flash-lite\",\"supportedGenerationMethods\":[\"generateContent\"]}]}");
                if (r.RequestUri!.ToString().Contains("flash-lite")) return Json(200, "{\"candidates\":[{\"content\":{\"parts\":[{\"text\":\"Rapide\"}]}}]}");
                return null;                                     // le modèle lent ne répond jamais
            });
            Assert.Equal("Rapide", await Ia(f, "gemini-lent-flash").DemanderAsync(null, [("user", "test")]));
            var journal = File.ReadAllText(IaService.FichierJournal);
            Assert.Contains("gemini-lent-flash", journal);
            Assert.Contains("délai dépassé", journal);
        }
        finally { IaService.DelaiReponse = TimeSpan.FromSeconds(40); }
    }

    [Fact]
    public async Task Une_surcharge_passagere_est_reessayee_une_fois()
    {
        var n = 0;
        var f = new Faux((r, _) => r.Method == HttpMethod.Get ? Json(500, "")
            : n++ == 0 ? Json(503, "{}") : Json(200, "{\"candidates\":[{\"content\":{\"parts\":[{\"text\":\"Me revoilà\"}]}}]}"));
        Assert.Equal("Me revoilà", await Ia(f).DemanderAsync(null, [("user", "test")]));
    }

    [Fact]
    public void L_historique_alterne_et_commence_par_l_utilisateur()
    {
        var t = AssistantService.Tours([new(false, "Bienvenue"), new(true, "a"), new(false, "secours", true), new(true, "b")], "c");
        Assert.Equal([("user", "a\nb\nc")], t);
    }
}
