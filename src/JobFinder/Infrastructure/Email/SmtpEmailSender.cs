using MailKit;
using MailKit.Net.Smtp;
using Microsoft.Extensions.Options;
using MimeKit;

namespace JobFinder.Infrastructure.Email;

public sealed record OutgoingEmail(string FromName, string To, string Subject, string Body, string AttachmentPath);

public interface IEmailSender
{
    // Throws EmailNotSentException when nothing went out. Any other exception means the outcome is unknown.
    Task SendAsync(OutgoingEmail email, CancellationToken ct);
}

public sealed class EmailNotSentException(string message, Exception? inner = null) : Exception(message, inner);

// Gmail keeps a copy of everything sent through its SMTP server in the Sent folder; not every provider does.
public sealed class SmtpEmailSender(IOptions<EmailOptions> options) : IEmailSender
{
    private const string NotConfigured = "Email is not configured: set Email__Address and Email__Password in .env.";

    private readonly EmailOptions _options = options.Value;

    public async Task SendAsync(OutgoingEmail email, CancellationToken ct)
    {
        if (!_options.IsConfigured)
            throw new EmailNotSentException(NotConfigured);

        MimeMessage message;
        try
        {
            message = await BuildAsync(email, _options.Address, ct);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ParseException)
        {
            throw new EmailNotSentException($"Could not build the email: {ex.Message}", ex);
        }

        using var client = new SmtpClient();
        try
        {
            await SignInAsync(client, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new EmailNotSentException($"Could not sign in to {_options.SmtpHost}: {ex.Message}", ex);
        }

        try
        {
            await client.SendAsync(new SendRequest(message), ct);
        }
        catch (SmtpCommandException ex)
        {
            throw new EmailNotSentException($"{_options.SmtpHost} refused the email: {ex.Message}", ex);
        }

        try
        {
            await client.DisconnectAsync(quit: true, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The email was already accepted; a failed goodbye doesn't change that.
        }
    }

    public async Task CheckLoginAsync(CancellationToken ct)
    {
        if (!_options.IsConfigured)
            throw new InvalidOperationException(NotConfigured);

        using var client = new SmtpClient();
        await SignInAsync(client, ct);
        await client.DisconnectAsync(quit: true, ct);
    }

    private async Task SignInAsync(SmtpClient client, CancellationToken ct)
    {
        await client.ConnectAsync(_options.SmtpHost, _options.SmtpPort, EmailOptions.Security(_options.SmtpPort), ct);
        await client.AuthenticateAsync(_options.Address!, _options.LoginPassword, ct);
    }

    private static async Task<MimeMessage> BuildAsync(OutgoingEmail email, string fromAddress, CancellationToken ct)
    {
        var body = new BodyBuilder { TextBody = email.Body };
        await body.Attachments.AddAsync(email.AttachmentPath, ct);

        return new MimeMessage
        {
            From = { new MailboxAddress(email.FromName, fromAddress) },
            To = { MailboxAddress.Parse(email.To) },
            Subject = email.Subject,
            Body = body.ToMessageBody(),
        };
    }
}
