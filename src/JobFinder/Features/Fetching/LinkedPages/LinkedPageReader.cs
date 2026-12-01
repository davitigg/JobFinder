using JobFinder.Infrastructure.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Playwright;

namespace JobFinder.Features.Fetching.LinkedPages;

public sealed class LinkedPageReader(
    HttpClient http,
    PageRenderer renderer,
    RobotsRules robots,
    IOptions<LinkedPagesOptions> options,
    TimeProvider time,
    ILogger<LinkedPageReader> logger)
{
    private const long MaxPageBytes = 3_000_000;

    private readonly int _maxPageChars = options.Value.MaxPageChars;
    private readonly Throttle _throttle = new(options.Value.RequestDelay, time);

    // A site that disallows the page in robots.txt is not asked for it at all, and one that refuses it (403) is
    // not asked again some other way: the browser only renders pages the site served.
    public async Task<string?> ReadAsync(string url, CancellationToken ct)
    {
        if (!await robots.IsAllowedAsync(new Uri(url), ct))
        {
            logger.LogInformation("Skipped {Url}: robots.txt disallows it", url);
            return null;
        }

        await _throttle.WaitAsync(ct);
        using var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();

        var mediaType = response.Content.Headers.ContentType?.MediaType ?? "";
        if (!mediaType.Contains("html", StringComparison.OrdinalIgnoreCase) || response.Content.Headers.ContentLength > MaxPageBytes)
            return null;

        var page = PageTextExtractor.Extract(await response.Content.ReadAsStringAsync(ct));
        if (!page.HasContent && options.Value.UseBrowser)
            page = await TryRenderAsync(url) ?? page;

        if (page.Text.Length == 0)
            return null;
        return page.Text.Length > _maxPageChars ? page.Text[.._maxPageChars] + "\n[truncated]" : page.Text;
    }

    // Pages that load as an empty JavaScript shell show their text once rendered.
    private async Task<PageText?> TryRenderAsync(string url)
    {
        try
        {
            var rendered = PageTextExtractor.Extract(await renderer.RenderAsync(url));
            return rendered.HasContent ? rendered : null;
        }
        catch (Exception ex) when (ex is PlaywrightException or TimeoutException or HttpRequestException)
        {
            logger.LogWarning("Could not render {Url} in the browser: {Error}", url, ex.Message);
            return null;
        }
    }
}
