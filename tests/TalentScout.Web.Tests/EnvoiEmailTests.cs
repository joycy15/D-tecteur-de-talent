using System.Net;
using System.Net.Sockets;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using TalentScout.Web.Data;
using TalentScout.Web.Services;

namespace TalentScout.Web.Tests;

public class EnvoiEmailTests
{
    private static EnvoiEmail Creer(Dictionary<string, string?> reglages, BoiteDemo boite)
        => new(new ConfigurationBuilder().AddInMemoryCollection(reglages).Build(), boite, NullLogger<EnvoiEmail>.Instance);

    [Fact]
    public async Task SansSmtp_LeLienVaDansLaBoiteDemo()
    {
        var boite = new BoiteDemo();
        var service = Creer([], boite);
        await service.SendPasswordResetLinkAsync(new ApplicationUser(), "a@b.fr", "https://site/reset?code=1&amp;x=2");

        Assert.False(service.SmtpConfigure);
        Assert.Equal("https://site/reset?code=1&x=2", boite.Lien("A@B.fr"));
    }

    [Fact]
    public async Task AvecSmtp_LEmailEstEnvoyeEtLeLienNEstPasAffiche()
    {
        using var serveur = new FauxSmtp();
        var boite = new BoiteDemo();
        var service = Creer(new()
        {
            ["Smtp:Host"] = "127.0.0.1", ["Smtp:Port"] = serveur.Port.ToString(),
            ["Smtp:EnableSsl"] = "false", ["Smtp:From"] = "contact@talents.fr",
        }, boite);

        await service.SendPasswordResetLinkAsync(new ApplicationUser(), "joueur@exemple.fr", "https://site/reset?code=abc");
        var recu = await serveur.Reception.Task.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.True(service.SmtpConfigure);
        Assert.Contains("RCPT TO:<joueur@exemple.fr>", recu);
        Assert.Contains("MAIL FROM:<contact@talents.fr>", recu);
        Assert.Contains("https://site/reset?code=abc", CorpsDecode(recu));
        Assert.Null(boite.Lien("joueur@exemple.fr"));
    }

    [Fact]
    public async Task SmtpInjoignable_NeLeveAucuneErreurEtNAfficheAucunLien()
    {
        var libre = new TcpListener(IPAddress.Loopback, 0); libre.Start();
        var port = ((IPEndPoint)libre.LocalEndpoint).Port; libre.Stop();
        var boite = new BoiteDemo();
        var service = Creer(new() { ["Smtp:Host"] = "127.0.0.1", ["Smtp:Port"] = port.ToString(), ["Smtp:EnableSsl"] = "false" }, boite);

        await service.SendPasswordResetLinkAsync(new ApplicationUser(), "x@y.fr", "https://site/reset?code=zzz");
        Assert.Null(boite.Lien("x@y.fr"));
    }

    private static string CorpsDecode(string transcription)
    {
        var lignes = transcription.Split('\n').Select(l => l.TrimEnd('\r')).ToList();
        var debut = lignes.FindIndex(l => l.StartsWith("Content-Transfer-Encoding: base64", StringComparison.OrdinalIgnoreCase));
        if (debut < 0) return transcription;
        var base64 = string.Concat(lignes.Skip(debut + 1).SkipWhile(l => l.Length == 0).TakeWhile(l => l.Length > 0));
        return Encoding.UTF8.GetString(Convert.FromBase64String(base64));
    }

    /// <summary>Serveur SMTP minimal pour les tests : accepte un message et en renvoie la transcription.</summary>
    private sealed class FauxSmtp : IDisposable
    {
        private readonly TcpListener _ecoute = new(IPAddress.Loopback, 0);
        public int Port => ((IPEndPoint)_ecoute.LocalEndpoint).Port;
        public TaskCompletionSource<string> Reception { get; } = new();

        public FauxSmtp() { _ecoute.Start(); _ = Task.Run(Servir); }

        private async Task Servir()
        {
            try
            {
                using var client = await _ecoute.AcceptTcpClientAsync();
                var flux = client.GetStream();
                using var lecteur = new StreamReader(flux, Encoding.UTF8);
                var transcription = new StringBuilder();
                async Task Dire(string t) => await flux.WriteAsync(Encoding.ASCII.GetBytes(t + "\r\n"));
                await Dire("220 faux smtp");
                var donnees = false;
                while (await lecteur.ReadLineAsync() is { } ligne)
                {
                    if (donnees)
                    {
                        if (ligne == ".") { donnees = false; await Dire("250 ok"); continue; }
                        transcription.AppendLine(ligne); continue;
                    }
                    transcription.AppendLine(ligne);
                    var cmd = ligne.ToUpperInvariant();
                    if (cmd.StartsWith("EHLO") || cmd.StartsWith("HELO")) await Dire("250 ok");
                    else if (cmd.StartsWith("DATA")) { donnees = true; await Dire("354 go"); }
                    else if (cmd.StartsWith("QUIT")) { await Dire("221 bye"); break; }
                    else await Dire("250 ok");
                }
                Reception.TrySetResult(transcription.ToString());
            }
            catch (Exception ex) { Reception.TrySetException(ex); }
        }

        public void Dispose() => _ecoute.Stop();
    }
}
