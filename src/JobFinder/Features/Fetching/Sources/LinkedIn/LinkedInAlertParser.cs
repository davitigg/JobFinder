using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using JobFinder.Infrastructure.Html;

namespace JobFinder.Features.Fetching.Sources.LinkedIn;

public sealed record LinkedInAlertJob(string JobId, string Title, string? Company, string? Location, string Text);

// Keyed on job links, the most stable part of the alert layout. Each job card sits inside one link:
// title, then "Company · Location", then badges such as "Actively recruiting".
public static partial class LinkedInAlertParser
{
    public static IReadOnlyList<LinkedInAlertJob> Parse(string html) =>
        new HtmlParser().ParseDocument(html)
            .QuerySelectorAll("a[href]")
            .Select(anchor => (Anchor: anchor, JobId: JobId(anchor)))
            .Where(link => link.JobId is not null)
            .GroupBy(link => link.JobId!)
            .Select(group => ToJob(group.Key, group.Select(link => link.Anchor)))
            .ToList();

    private static LinkedInAlertJob ToJob(string jobId, IEnumerable<IElement> anchors)
    {
        // The company logo has a link of its own, without text.
        var card = anchors.MaxBy(anchor => anchor.TextContent.Trim().Length)!;
        var lines = HtmlText.ToPlain(card, includeLinkTargets: false)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (lines.Length == 0)
            throw new FormatException($"LinkedIn alert job {jobId} has no text");

        var (company, location) = lines.ElementAtOrDefault(1)?.Split(" · ", 2) is [var c, var l] ? (c, l) : (null, null);
        return new LinkedInAlertJob(jobId, lines[0], company, location, string.Join('\n', lines));
    }

    private static string? JobId(IElement anchor) =>
        JobLink().Match(anchor.GetAttribute("href") ?? "") is { Success: true } match ? match.Groups[1].Value : null;

    [GeneratedRegex(@"linkedin\.com/(?:comm/)?jobs/view/(?:[^/?#]*-)?(\d{6,})", RegexOptions.IgnoreCase)]
    private static partial Regex JobLink();
}
