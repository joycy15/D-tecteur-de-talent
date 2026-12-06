using System.Net;
using System.Net.Mail;

namespace FootTalent.Services;

/// <summary>
/// Envoi d'e-mails par SMTP si les variables d'environnement FOOTTALENT_SMTP_HOST (et, au besoin,
/// FOOTTALENT_SMTP_PORT, FOOTTALENT_SMTP_USER, FOOTTALENT_SMTP_PASSWORD, FOOTTALENT_SMTP_FROM) sont définies.
/// Sinon l'application est en « mode démonstration » : le code de réinitialisation est affiché à l'écran.
/// </summary>
public class MailService
{
    private static string? Env(string name) => Environment.GetEnvironmentVariable(name);

    public bool IsConfigured => !string.IsNullOrWhiteSpace(Env("FOOTTALENT_SMTP_HOST"));

    public async Task SendAsync(string to, string subject, string body)
    {
        var port = int.TryParse(Env("FOOTTALENT_SMTP_PORT"), out var p) ? p : 587;
        var user = Env("FOOTTALENT_SMTP_USER");
        using var client = new SmtpClient(Env("FOOTTALENT_SMTP_HOST"), port) { EnableSsl = true };
        if (!string.IsNullOrEmpty(user))
            client.Credentials = new NetworkCredential(user, Env("FOOTTALENT_SMTP_PASSWORD"));
        var from = Env("FOOTTALENT_SMTP_FROM") ?? user ?? "no-reply@foottalent.local";
        await client.SendMailAsync(new MailMessage(from, to, subject, body));
    }
}
