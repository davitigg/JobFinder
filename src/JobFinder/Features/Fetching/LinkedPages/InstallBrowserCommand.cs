namespace JobFinder.Features.Fetching.LinkedPages;

// Playwright's own Chromium, for machines without Edge: what playwright.ps1 does, without PowerShell.
// The browser goes into the current user's cache, so run it as the user the scheduled tasks run as. The
// system libraries Chromium needs on Linux are a separate step because installing them takes root.
public sealed class InstallBrowserCommand
{
    public Task<int> RunAsync(bool systemDependencies) =>
        Task.FromResult(Microsoft.Playwright.Program.Main(systemDependencies ? ["install-deps", "chromium"] : ["install", "chromium"]));
}
