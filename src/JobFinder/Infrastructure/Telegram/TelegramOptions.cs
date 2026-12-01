using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;

namespace JobFinder.Infrastructure.Telegram;

public sealed class TelegramOptions
{
    public const string Section = "Telegram";

    [Required]
    public Uri ApiBaseUrl { get; set; } = null!;

    // Secrets: set in .env as Telegram__BotToken and Telegram__ChatId.
    public string? BotToken { get; set; }

    public string? ChatId { get; set; }

    // How long one getUpdates request waits for a button press before returning empty.
    [Range(typeof(TimeSpan), "00:00:01", "00:01:40")]
    public TimeSpan PollTimeout { get; set; }

    [MemberNotNullWhen(true, nameof(BotToken), nameof(ChatId))]
    public bool IsConfigured => !string.IsNullOrWhiteSpace(BotToken) && !string.IsNullOrWhiteSpace(ChatId);
}
