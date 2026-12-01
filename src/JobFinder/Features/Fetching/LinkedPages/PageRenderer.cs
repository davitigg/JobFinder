using System.Net;
using JobFinder.Infrastructure.Http;
using Microsoft.Extensions.Options;
using Microsoft.Playwright;

namespace JobFinder.Features.Fetching.LinkedPages;

// Renders pages in a headless installed browser. It starts on first use and is shared for the rest of the run.
// Pages see Http:UserAgent, the same name as JobFinder's other requests, instead of the browser's own.
public sealed class PageRenderer(IOptions<LinkedPagesOptions> options, IOptions<HttpOptions> http) : IAsyncDisposable
{
    private IPlaywright? _playwright;
    private IBrowser? _browser;

    public async Task<string> RenderAsync(string url)
    {
        var page = await (await BrowserAsync()).NewPageAsync(new() { UserAgent = http.Value.UserAgent });
        try
        {
            var response = await page.GotoAsync(url, new() { WaitUntil = WaitUntilState.DOMContentLoaded, Timeout = (float)options.Value.NavigationTimeout.TotalMilliseconds });
            if (response is { Ok: false })
                throw new HttpRequestException($"browser GET {url} returned {response.Status}", null, (HttpStatusCode)response.Status);

            try
            {
                await page.WaitForLoadStateAsync(LoadState.NetworkIdle, new() { Timeout = (float)options.Value.SettleTimeout.TotalMilliseconds });
            }
            catch (TimeoutException)
            {
                // Apps that keep polling never go idle; by now the job text has rendered.
            }
            return await page.ContentAsync();
        }
        finally
        {
            await page.CloseAsync();
        }
    }

    public async Task<string> CheckAsync() => $"{Channel} {(await BrowserAsync()).Version}";

    // Unset, it is Edge on Windows, where it is always installed, and elsewhere Playwright's own Chromium,
    // which the install-browser command downloads.
    public string Channel => options.Value.BrowserChannel is { Length: > 0 } channel ? channel
        : OperatingSystem.IsWindows() ? "msedge"
        : "chromium";

    private async Task<IBrowser> BrowserAsync()
    {
        _playwright ??= await Playwright.CreateAsync();
        return _browser ??= await _playwright.Chromium.LaunchAsync(new() { Channel = Channel, Headless = true });
    }

    public async ValueTask DisposeAsync()
    {
        if (_browser is not null)
            await _browser.DisposeAsync();
        _playwright?.Dispose();
    }
}
