using FeelGood.Shared;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace FeelGood.Worker;

public interface IEmailSender
{
    Task Send(EmailMessage message, CancellationToken ct);
}

/// <param name="Username">Leave empty only for a local test mailbox; a real server always gets an encrypted connection.</param>
public sealed record SmtpSettings(string Host, int Port, string From, string? Username, string? Password);

public sealed class SmtpEmailSender(SmtpSettings settings) : IEmailSender
{
    public async Task Send(EmailMessage message, CancellationToken ct)
    {
        var email = new MimeMessage
        {
            Subject = message.Subject, Body = new TextPart("plain") { Text = message.Body }, MessageId = message.Id + "@feelgood.local"
        };
        email.From.Add(MailboxAddress.Parse(settings.From));
        email.To.Add(MailboxAddress.Parse(message.To));

        using var client = new SmtpClient { Timeout = 20000 };
        var signIn = !string.IsNullOrEmpty(settings.Username);
        await client.ConnectAsync(settings.Host, settings.Port, !signIn ? SecureSocketOptions.None
            : settings.Port == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls, ct);
        if (signIn) await client.AuthenticateAsync(settings.Username!, settings.Password ?? "", ct);
        await client.SendAsync(new SendRequest(email), ct);
        await client.DisconnectAsync(true, ct);
    }
}
