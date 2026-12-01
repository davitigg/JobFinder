using MailKit;
using MailKit.Net.Imap;
using MailKit.Search;
using Microsoft.Extensions.Options;
using MimeKit;
using MimeKit.Cryptography;

namespace JobFinder.Infrastructure.Email;

public sealed class MailInbox(IOptions<EmailOptions> options)
{
    private const string NotConfigured = "Email is not configured: set Email__Address and Email__Password in .env.";

    private readonly EmailOptions _options = options.Value;

    public bool IsConfigured => _options.IsConfigured;

    // Read-only: messages stay unread and where they are.
    public async Task<IReadOnlyList<MimeMessage>> ReadAsync(string sender, DateTimeOffset since, CancellationToken ct)
    {
        using var client = await ConnectAsync(ct);

        // All Mail, so alerts that a filter archived or labelled are found too.
        var folder = client.Capabilities.Contains(ImapCapability.SpecialUse)
            ? client.GetFolder(SpecialFolder.All) ?? client.Inbox
            : client.Inbox;
        await folder.OpenAsync(FolderAccess.ReadOnly, ct);

        var uids = await folder.SearchAsync(SearchQuery.FromContains(sender).And(SearchQuery.DeliveredAfter(since.UtcDateTime)), ct);
        var messages = new List<MimeMessage>(uids.Count);
        foreach (var uid in uids)
            messages.Add(await folder.GetMessageAsync(uid, ct));

        await client.DisconnectAsync(true, ct);
        return messages;
    }

    public async Task CheckLoginAsync(CancellationToken ct)
    {
        using var client = await ConnectAsync(ct);
        await client.DisconnectAsync(true, ct);
    }

    // The From header is easy to fake. The receiving server records whether the sender's domain vouched for
    // the message (DMARC) in the topmost Authentication-Results header; lower ones may come from the sender.
    public static bool IsAuthenticFrom(MimeMessage message, string domain, string authServer)
    {
        if (TopmostResults(message) is not { } results)
            return false;

        var server = results.AuthenticationServiceIdentifier ?? "";
        return (server.Equals(authServer, StringComparison.OrdinalIgnoreCase) || server.EndsWith("." + authServer, StringComparison.OrdinalIgnoreCase))
            && results.Results.Any(result =>
                result.Method.Equals("dmarc", StringComparison.OrdinalIgnoreCase)
                && result.Result.Equals("pass", StringComparison.OrdinalIgnoreCase)
                && result.Properties.Any(p =>
                    p.PropertyType.Equals("header", StringComparison.OrdinalIgnoreCase)
                    && p.Property.Equals("from", StringComparison.OrdinalIgnoreCase)
                    && p.Value.Equals(domain, StringComparison.OrdinalIgnoreCase)));
    }

    public bool IsAuthenticFrom(MimeMessage message, string domain) => IsAuthenticFrom(message, domain, _options.AuthServer);

    public string AuthServer => _options.AuthServer;

    // What to set Email:AuthServer to, read from an alert that failed the check. Providers with one server
    // name per host (mx3.messagingengine.com) get its domain, which matches all of them.
    public static string AuthServerAdvice(MimeMessage message)
    {
        if (TopmostResults(message)?.AuthenticationServiceIdentifier is not { Length: > 0 } server)
            return "their Authentication-Results header names no server, so alerts in this mailbox can't pass the sender check";

        var labels = server.Split('.');
        var setting = labels.Length >= 3 ? string.Join('.', labels[1..]) : server;
        return $"their Authentication-Results come from {server}; set Email:AuthServer to {setting}";
    }

    private static AuthenticationResults? TopmostResults(MimeMessage message) =>
        message.Headers.FirstOrDefault(h => h.Id == HeaderId.AuthenticationResults) is { } header
        && AuthenticationResults.TryParse(header.RawValue, out var results)
            ? results
            : null;

    private async Task<ImapClient> ConnectAsync(CancellationToken ct)
    {
        if (!_options.IsConfigured)
            throw new InvalidOperationException(NotConfigured);

        var client = new ImapClient();
        try
        {
            await client.ConnectAsync(_options.ImapHost, _options.ImapPort, EmailOptions.Security(_options.ImapPort), ct);
            await client.AuthenticateAsync(_options.Address, _options.LoginPassword, ct);
            return client;
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }
}
