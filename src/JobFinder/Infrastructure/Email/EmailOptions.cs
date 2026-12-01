using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;
using MailKit.Security;

namespace JobFinder.Infrastructure.Email;

// The mailbox that receives LinkedIn alerts and sends applications. The defaults in appsettings.json are Gmail's.
public sealed partial class EmailOptions
{
    public const string Section = "Email";

    [Required]
    public string ImapHost { get; set; } = "";

    [Range(1, 65535)]
    public int ImapPort { get; set; }

    [Required]
    public string SmtpHost { get; set; } = "";

    [Range(1, 65535)]
    public int SmtpPort { get; set; }

    // The server that writes the topmost Authentication-Results header of incoming mail: mx.google.com for Gmail.
    // A domain also matches its hosts, so messagingengine.com covers mx1.messagingengine.com.
    [Required]
    public string AuthServer { get; set; } = "";

    // Secrets: set in .env as Email__Address and Email__Password.
    public string? Address { get; set; }

    public string? Password { get; set; }

    [MemberNotNullWhen(true, nameof(Address), nameof(Password))]
    public bool IsConfigured => !string.IsNullOrWhiteSpace(Address) && !string.IsNullOrWhiteSpace(Password);

    // Gmail shows an app password as four groups of four letters and it gets pasted that way; the login needs
    // it without the spaces. Any other password is used exactly as written.
    public string LoginPassword => Password is { } password && AppPasswordGroups().IsMatch(password) ? password.Replace(" ", "") : Password ?? "";

    [GeneratedRegex("^[a-zA-Z]{4}( [a-zA-Z]{4}){3}$")]
    private static partial Regex AppPasswordGroups();

    // TLS from the start on the implicit-TLS ports, required STARTTLS on any other: never a plain-text login.
    public static SecureSocketOptions Security(int port) =>
        port is 465 or 993 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls;
}
