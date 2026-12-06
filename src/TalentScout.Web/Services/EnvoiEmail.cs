using System.Net;
using System.Net.Mail;
using System.Collections.Concurrent;
using Microsoft.AspNetCore.Identity;
using TalentScout.Web.Data;

namespace TalentScout.Web.Services;

/// <summary>
/// Dernier lien de réinitialisation par adresse e-mail. Sert uniquement au mode démonstration
/// (aucun serveur d'e-mail configuré) : la page « mot de passe oublié » affiche alors le lien.
/// </summary>
public sealed class BoiteDemo
{
    private readonly ConcurrentDictionary<string, string> _liens = new(StringComparer.OrdinalIgnoreCase);
    public void Deposer(string email, string lien) => _liens[email] = lien;
    public string? Lien(string? email) => email is not null && _liens.TryGetValue(email, out var l) ? l : null;
}

/// <summary>
/// Envoie les e-mails par SMTP si Smtp:Host est configuré, sinon dépose le lien dans la boîte de démonstration.
/// Réglages : Smtp:Host, Smtp:Port (587 par défaut), Smtp:User, Smtp:Password, Smtp:From,
/// Smtp:EnableSsl (true par défaut : STARTTLS/SSL, à mettre à false seulement pour un serveur de test local).
/// </summary>
public sealed class EnvoiEmail(IConfiguration config, BoiteDemo boite, ILogger<EnvoiEmail> logger) : IEmailSender<ApplicationUser>
{
    public bool SmtpConfigure => !string.IsNullOrWhiteSpace(config["Smtp:Host"]);

    public Task SendConfirmationLinkAsync(ApplicationUser user, string email, string confirmationLink) => Task.CompletedTask;

    public Task SendPasswordResetCodeAsync(ApplicationUser user, string email, string resetCode) => Task.CompletedTask;

    public async Task SendPasswordResetLinkAsync(ApplicationUser user, string email, string resetLink)
    {
        var lien = WebUtility.HtmlDecode(resetLink);
        if (!SmtpConfigure)
        {
            boite.Deposer(email, lien);
            logger.LogInformation("Mode démo : lien de réinitialisation pour {Email} : {Lien}", email, lien);
            return;
        }

        try
        {
            using var client = CreerClient();
            using var message = ConstruireMessage(email, lien);
            await client.SendMailAsync(message);
            logger.LogInformation("E-mail de réinitialisation envoyé à {Email}", email);
        }
        catch (Exception ex)
        {
            // Pas de lien affiché à l'écran en cas d'échec : il donnerait accès au compte.
            logger.LogError(ex, "Échec de l'envoi de l'e-mail de réinitialisation à {Email}", email);
        }
    }

    private SmtpClient CreerClient()
    {
        var port = int.TryParse(config["Smtp:Port"], out var p) ? p : 587;
        var ssl = !bool.TryParse(config["Smtp:EnableSsl"], out var e) || e;
        var client = new SmtpClient(config["Smtp:Host"], port) { EnableSsl = ssl, Timeout = 15000 };
        if (!string.IsNullOrEmpty(config["Smtp:User"]))
            client.Credentials = new NetworkCredential(config["Smtp:User"], config["Smtp:Password"]);
        return client;
    }

    internal MailMessage ConstruireMessage(string email, string lien)
    {
        var from = config["Smtp:From"] ?? config["Smtp:User"] ?? "no-reply@talentscout.local";
        var lienHtml = WebUtility.HtmlEncode(lien);
        return new MailMessage(from, email, "Détecteur de talents : réinitialisation du mot de passe",
            $"<p>Bonjour,</p><p>Pour choisir un nouveau mot de passe, <a href=\"{lienHtml}\">cliquez ici</a>.</p><p>Si vous n'êtes pas à l'origine de cette demande, ignorez ce message.</p>")
        { IsBodyHtml = true };
    }
}
