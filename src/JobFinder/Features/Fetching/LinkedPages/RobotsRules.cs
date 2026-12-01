namespace JobFinder.Features.Fetching.LinkedPages;

// Minimal robots.txt check for the "User-agent: *" group: a path is blocked if it starts with any Disallow
// prefix. Allow lines and wildcards are ignored, which errs toward blocking.
public sealed class RobotsRules(HttpClient http)
{
    private readonly Dictionary<string, IReadOnlyList<string>> _disallowedByHost = new(StringComparer.OrdinalIgnoreCase);

    public async Task<bool> IsAllowedAsync(Uri url, CancellationToken ct)
    {
        var host = url.GetLeftPart(UriPartial.Authority);
        if (!_disallowedByHost.TryGetValue(host, out var disallowed))
        {
            disallowed = await LoadAsync(host, ct);
            _disallowedByHost[host] = disallowed;
        }

        return !disallowed.Any(prefix => url.AbsolutePath.StartsWith(prefix, StringComparison.Ordinal));
    }

    public static IReadOnlyList<string> Parse(string robotsTxt)
    {
        var disallowed = new List<string>();
        var inStarGroup = false;
        var lastWasAgent = false;

        foreach (var rawLine in robotsTxt.Split('\n'))
        {
            var line = rawLine.Split('#')[0].Trim();
            var colon = line.IndexOf(':');
            if (colon <= 0)
                continue;

            var field = line[..colon].Trim().ToLowerInvariant();
            var value = line[(colon + 1)..].Trim();

            if (field == "user-agent")
            {
                inStarGroup = (lastWasAgent && inStarGroup) || value == "*";
                lastWasAgent = true;
                continue;
            }

            lastWasAgent = false;
            if (inStarGroup && field == "disallow" && value.Length > 0)
                disallowed.Add(value);
        }

        return disallowed;
    }

    // No robots.txt, or one that can't be read, means no restrictions.
    private async Task<IReadOnlyList<string>> LoadAsync(string host, CancellationToken ct)
    {
        try
        {
            using var response = await http.GetAsync(host + "/robots.txt", ct);
            return response.IsSuccessStatusCode ? Parse(await response.Content.ReadAsStringAsync(ct)) : [];
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            return [];
        }
    }
}
