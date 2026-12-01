namespace JobFinder.Features.Alerts;

public sealed class AlertOptions
{
    public const string Section = "Alerts";

    // Unsent matches fetched within this window are sent; a lowered threshold won't resend stale jobs.
    public TimeSpan NotifyWindow { get; set; }

    // Telegram allows about one message per second in a chat.
    public TimeSpan SendDelay { get; set; }
}
