using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;

namespace JobFinder.Features.Fetching.LinkedPages;

// Many ads are a short intro plus a link to the employer's hiring page, where the real requirements are.
public sealed partial class LinkPicker(IOptions<LinkedPagesOptions> options)
{
    private readonly LinkedPagesOptions _options = options.Value;

    public IReadOnlyList<string> Pick(string adText)
    {
        if (adText.Length >= _options.ShortAdChars)
            return [];

        var links = new List<string>();
        foreach (Match match in Url().Matches(adText))
        {
            var url = match.Value.TrimEnd('.', ',', ';', ':', '!', '?', '\'', '"');
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || IsSkipped(uri) || links.Contains(url))
                continue;

            links.Add(url);
            if (links.Count == _options.MaxLinksPerAd)
                break;
        }
        return links;
    }

    // Company home pages say nothing about the job either.
    private bool IsSkipped(Uri uri) =>
        uri.Scheme is not ("http" or "https")
        || (uri.AbsolutePath.Length <= 1 && uri.Query.Length == 0)
        || _options.SkippedHosts.Any(host => uri.Host.Equals(host, StringComparison.OrdinalIgnoreCase)
                                             || uri.Host.EndsWith("." + host, StringComparison.OrdinalIgnoreCase))
        || FileExtension().IsMatch(uri.AbsolutePath);

    [GeneratedRegex(@"https?://[^\s()<>""']+")]
    private static partial Regex Url();

    [GeneratedRegex(@"\.(png|jpe?g|gif|webp|pdf|docx?|xlsx?|zip)$", RegexOptions.IgnoreCase)]
    private static partial Regex FileExtension();
}
