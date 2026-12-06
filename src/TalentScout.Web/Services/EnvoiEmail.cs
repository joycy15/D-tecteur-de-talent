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
/// Envoie les e-mails par SMTP si Smtp:Host est configuré (Smtp:Port, Smtp:User, Smtp:Password, Smtp:From),
/// sinon dépose le lien dans la boîte de démonstration.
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

        var port = int.TryParse(config["Smtp:Port"], out var p) ? p : 587;
        using var client = new SmtpClient(config["Smtp:Host"], port) { EnableSsl = true };
        if (!string.IsNullOrEmpty(config["Smtp:User"]))
            client.Credentials = new NetworkCredential(config["Smtp:User"], config["Smtp:Password"]);
        var from = config["Smtp:From"] ?? config["Smtp:User"] ?? "no-reply@talentscout.local";
        var message = new MailMessage(from, email, "Détecteur de talents : réinitialisation du mot de passe",
            $"<p>Bonjour,</p><p>Pour choisir un nouveau mot de passe, <a href=\"{lien}\">cliquez ici</a>.</p><p>Si vous n'êtes pas à l'origine de cette demande, ignorez ce message.</p>")
        { IsBodyHtml = true };
        await client.SendMailAsync(message);
    }
}
