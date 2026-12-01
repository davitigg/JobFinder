using System.ComponentModel.DataAnnotations;

namespace JobFinder.Features.Fetching.LinkedPages;

public sealed class LinkedPagesOptions
{
    public const string Section = "Fetching:LinkedPages";

    // Longer ads already carry their details, so only shorter ones get their links followed.
    [Range(1, int.MaxValue)]
    public int ShortAdChars { get; set; }

    [Range(1, 10)]
    public int MaxLinksPerAd { get; set; }

    [Range(1, int.MaxValue)]
    public int MaxPageChars { get; set; }

    [Range(1, int.MaxValue)]
    public int MaxJobsPerRun { get; set; }

    public TimeSpan RequestDelay { get; set; }

    // Pages that refuse plain HTTP clients or load as an empty JavaScript shell are read in a headless browser.
    // When off, those pages are skipped.
    public bool UseBrowser { get; set; }

    // msedge, chrome or chromium (Playwright's own, from install-browser). Empty picks msedge on Windows and
    // chromium elsewhere.
    public string BrowserChannel { get; set; } = "";

    public TimeSpan NavigationTimeout { get; set; }

    // How long to wait for a JavaScript page to stop loading data before reading what has rendered.
    public TimeSpan SettleTimeout { get; set; }

    // Hosts whose links never describe the job: the job boards themselves, social media, maps.
    public string[] SkippedHosts { get; set; } = [];
}
