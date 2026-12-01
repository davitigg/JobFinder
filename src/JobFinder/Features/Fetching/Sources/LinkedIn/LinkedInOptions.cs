using System.ComponentModel.DataAnnotations;

namespace JobFinder.Features.Fetching.Sources.LinkedIn;

public sealed class LinkedInOptions
{
    public const string Section = "Fetching:LinkedIn";

    // Also needs Email__Address and Email__Password; without them the source is skipped.
    public bool Enabled { get; set; }

    [Required]
    public string AlertSender { get; set; } = "";

    // Alert emails must pass DMARC for this domain, as recorded by Email:AuthServer.
    [Required]
    public string SenderDomain { get; set; } = "";

    // Alerts arrive daily; a longer window catches up after the PC was off for a few days.
    public TimeSpan Lookback { get; set; }

    // Format string; {0} is the LinkedIn job id. Alert links carry tracking parameters, so the link is rebuilt.
    [Required]
    public string JobPageUrl { get; set; } = "";
}
