using System.Net;
using System.Text;
using System.Text.Json;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using JobFinder.Infrastructure.Html;

namespace JobFinder.Features.Fetching.LinkedPages;

// HasContent is false for a JavaScript shell: the server sent only the page frame and its metadata.
public sealed record PageText(string Text, bool HasContent);

public static class PageTextExtractor
{
    private const int MinContentChars = 200;

    public static PageText Extract(string html)
    {
        var document = new HtmlParser().ParseDocument(html);

        var posting = ReadJobPosting(document);
        if (posting.Length > MinContentChars)
            return new PageText(posting, HasContent: true);

        // Form controls go, but not <form> itself: apply pages often wrap the whole job text in it.
        foreach (var noise in document.QuerySelectorAll(
                     "script, style, noscript, svg, iframe, nav, header, footer, select, button, input, textarea, label").ToList())
            noise.Remove();

        var root = document.QuerySelector("main, article, [role=main]") ?? document.Body;
        var text = root is null ? "" : HtmlText.ToPlain(root);
        if (text.Length > MinContentChars)
            return new PageText(text, HasContent: true);

        var meta = new[] { "og:title", "og:description", "description" }
            .Select(name => document.QuerySelector($"meta[property='{name}'], meta[name='{name}']")?.GetAttribute("content")?.Trim());
        var fallback = string.Join("\n", new[] { text, posting }.Concat(meta).Where(s => !string.IsNullOrEmpty(s)).Distinct());
        return new PageText(fallback, HasContent: false);
    }

    private static string ReadJobPosting(IDocument document)
    {
        foreach (var script in document.QuerySelectorAll("script[type='application/ld+json']"))
        {
            try
            {
                using var json = JsonDocument.Parse(script.TextContent);
                if (FindJobPosting(json.RootElement) is { } posting)
                    return DescribeJobPosting(posting);
            }
            catch (JsonException)
            {
                // Broken JSON-LD is common; the page text is the fallback.
            }
        }
        return "";
    }

    private static JsonElement? FindJobPosting(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Array)
            return element.EnumerateArray().Select(FindJobPosting).FirstOrDefault(e => e is not null);

        if (element.ValueKind != JsonValueKind.Object)
            return null;

        if (element.TryGetProperty("@type", out var type) && IsJobPostingType(type))
            return element;

        return element.TryGetProperty("@graph", out var graph) ? FindJobPosting(graph) : null;
    }

    private static bool IsJobPostingType(JsonElement type) => type.ValueKind switch
    {
        JsonValueKind.String => type.GetString() == "JobPosting",
        JsonValueKind.Array => type.EnumerateArray().Any(t => t.ValueKind == JsonValueKind.String && t.GetString() == "JobPosting"),
        _ => false,
    };

    private static string DescribeJobPosting(JsonElement posting)
    {
        var sb = new StringBuilder();
        var title = Str(posting, "title");
        var company = posting.TryGetProperty("hiringOrganization", out var org) ? Str(org, "name") : null;
        if (title is not null)
            sb.Append(title).Append(company is null ? "" : " at " + company).Append('\n');

        var places = JobLocations(posting);
        if (Str(posting, "jobLocationType") == "TELECOMMUTE")
            places.Add("remote");
        if (places.Count > 0)
            sb.Append("Location: ").Append(string.Join("; ", places.Distinct())).Append('\n');

        if (posting.TryGetProperty("employmentType", out var employment))
        {
            var types = employment.ValueKind == JsonValueKind.Array
                ? string.Join(", ", employment.EnumerateArray().Select(e => e.ToString()))
                : employment.ToString();
            sb.Append("Employment: ").Append(types).Append('\n');
        }

        // Some sites HTML-encode the description HTML a second time.
        var description = Str(posting, "description") ?? "";
        if (description.Contains("&lt;", StringComparison.Ordinal))
            description = WebUtility.HtmlDecode(description);
        sb.Append('\n').Append(HtmlText.FromHtml(description));

        return sb.ToString().Trim();
    }

    private static List<string> JobLocations(JsonElement posting)
    {
        var places = new List<string>();
        if (!posting.TryGetProperty("jobLocation", out var location))
            return places;

        var entries = location.ValueKind == JsonValueKind.Array ? location.EnumerateArray().ToArray() : [location];
        foreach (var place in entries)
        {
            if (place.ValueKind != JsonValueKind.Object || !place.TryGetProperty("address", out var address))
                continue;

            var country = address.TryGetProperty("addressCountry", out var c) && c.ValueKind == JsonValueKind.Object
                ? Str(c, "name")
                : Str(address, "addressCountry");
            places.Add(string.Join(", ", new[] { Str(address, "addressLocality"), country }.Where(s => !string.IsNullOrEmpty(s))));
        }
        return places;
    }

    private static string? Str(JsonElement element, string property) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
