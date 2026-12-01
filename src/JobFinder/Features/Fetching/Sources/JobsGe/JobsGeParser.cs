using System.Globalization;
using System.Text.RegularExpressions;
using AngleSharp.Html.Dom;
using AngleSharp.Html.Parser;
using JobFinder.Infrastructure.Html;

namespace JobFinder.Features.Fetching.Sources.JobsGe;

public sealed record JobsGeAd(string Text, Uri? FullTextUrl);

public static partial class JobsGeParser
{
    public static IReadOnlyList<JobListing> ParseListing(string html, DateOnly today, Func<string, Uri> jobPageUrl)
    {
        var document = new HtmlParser().ParseDocument(html);
        var listings = new List<JobListing>();

        foreach (var row in document.QuerySelectorAll("tr"))
        {
            var link = row.QuerySelector("a[href*='view=jobs&id=']");
            var idMatch = JobId().Match(link?.GetAttribute("href") ?? "");
            var cells = row.Children.Where(c => c.LocalName == "td").ToList();
            if (link is null || !idMatch.Success || cells.Count < 6)
                continue;

            var id = idMatch.Groups[1].Value;
            var published = ParseDayMonth(cells[4].TextContent, today, inPast: true);
            var company = Clean(cells[3].TextContent);

            listings.Add(new JobListing(
                id,
                Clean(link.TextContent),
                company.Length > 0 ? company : null,
                jobPageUrl(id).ToString(),
                Location: null,
                published,
                ParseDayMonth(cells[5].TextContent, published ?? today, inPast: false)));
        }

        return listings.DistinctBy(l => l.SourceId).ToList();
    }

    // An ad's full text is in one language only; the other language's page shows a stub that
    // links to it. FullTextUrl is that link when this page is the stub.
    public static JobsGeAd ParseAd(string html, Uri baseUrl)
    {
        var document = new HtmlParser().ParseDocument(html);
        var table = document.QuerySelector("#job table.dtable") as IHtmlTableElement
            ?? throw new FormatException("jobs.ge job page has no #job table.dtable");

        // Rows of this table only: ads that use tables of their own would otherwise yield an inner cell.
        var body = table.Rows.SelectMany(row => row.Cells)
            .Where(td => !td.ClassList.Contains("dtitle"))
            .LastOrDefault(td => td.TextContent.Trim().Length > 0);

        if (body is null)
            return new JobsGeAd("", null);

        var otherLanguage = body.QuerySelectorAll("a[href]")
            .Select(a => a.GetAttribute("href")!)
            .FirstOrDefault(href => OtherLanguageLink().IsMatch(href));

        return new JobsGeAd(HtmlText.ToPlain(body), otherLanguage is null ? null : new Uri(baseUrl, otherLanguage));
    }

    // Listing dates have no year ("30 November"). Published dates are never in the future;
    // deadlines are never before the publish date.
    public static DateOnly? ParseDayMonth(string text, DateOnly reference, bool inPast)
    {
        if (!DateOnly.TryParseExact(Clean(text) + " " + reference.Year, "d MMMM yyyy",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            return null;

        return (inPast, date > reference, date < reference) switch
        {
            (true, true, _) => date.AddYears(-1),
            (false, _, true) => date.AddYears(1),
            _ => date,
        };
    }

    private static string Clean(string text) => Whitespace().Replace(text, " ").Trim();

    [GeneratedRegex(@"[?&]id=(\d+)")]
    private static partial Regex JobId();

    [GeneratedRegex(@"^/(en|ge)/ads/\?view=jobs&id=\d+$")]
    private static partial Regex OtherLanguageLink();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
