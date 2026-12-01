using System.Diagnostics;
using JobFinder.Cli;
using JobFinder.Features.Alerts;
using JobFinder.Features.Applying;
using JobFinder.Features.Fetching;
using JobFinder.Features.Fetching.LinkedPages;
using JobFinder.Features.Fetching.Sources;
using JobFinder.Features.Fetching.Sources.HrGe;
using JobFinder.Features.Fetching.Sources.JobsGe;
using JobFinder.Features.Fetching.Sources.LinkedIn;
using JobFinder.Features.Scoring;
using JobFinder.Features.Scoring.Models;
using JobFinder.Infrastructure.Email;
using JobFinder.Infrastructure.Http;
using JobFinder.Infrastructure.Telegram;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Playwright;

namespace JobFinder.Features.Admin;

// Tries every outside dependency once, so a broken setup shows up here instead of in a scheduled run.
// The model check scores one made-up ad, the same way a run would.
public sealed class DoctorCommand(IServiceProvider services)
{
    private int _failures;
    private CancellationToken _ct;

    public async Task<int> RunAsync(CancellationToken ct)
    {
        _ct = ct;
        if (!Check("Settings", CheckSettings))
            return ExitCode.Failed;

        var applying = Options<ApplyingOptions>();
        await CheckAsync("Profile", async () =>
            $"{applying.ProfilePath}, name {(await CandidateProfile.LoadAsync(applying.ProfilePath, ct)).Name}");
        Check("CV", () => File.Exists(applying.CvPath)
            ? applying.CvPath
            : throw new FileNotFoundException($"{Path.GetFullPath(applying.CvPath)} does not exist; set Applying:CvPath"));

        var telegram = services.GetRequiredService<TelegramApi>();
        await CheckAsync("Telegram", async () =>
            $"bot @{await telegram.GetBotUsernameAsync(ct)}, chat {await telegram.GetChatNameAsync(ct)}");

        await CheckEmailAsync(ct);
        await CheckModelAsync(ct);
        await CheckBrowserAsync();

        var sources = services.GetServices<IJobSource>().Where(s => s.IsEnabled).Select(s => s.Name).ToList();
        Report("Sources", sources.Count > 0 ? "ok" : "FAIL", sources.Count > 0 ? string.Join(", ", sources) : "every source is turned off");
        if (sources.Count == 0)
            _failures++;

        return _failures == 0 ? ExitCode.Ok : ExitCode.Failed;
    }

    private string CheckSettings()
    {
        _ = Options<HttpOptions>();
        _ = Options<TelegramOptions>();
        _ = Options<EmailOptions>();
        _ = Options<FetchingOptions>();
        _ = Options<HrGeOptions>();
        _ = Options<JobsGeOptions>();
        _ = Options<LinkedInOptions>();
        _ = Options<LinkedPagesOptions>();
        _ = Options<AlertOptions>();
        _ = Options<ApplyingOptions>();
        var scoring = Options<ScoringOptions>();
        _ = scoring.Provider == ScoringProvider.ClaudeCode ? Options<ClaudeCodeOptions>() : (object)Options<OpenAiCompatibleOptions>();
        return "valid";
    }

    private async Task CheckEmailAsync(CancellationToken ct)
    {
        var email = Options<EmailOptions>();
        var linkedIn = Options<LinkedInOptions>();
        if (!email.IsConfigured)
        {
            Report("Email", linkedIn.Enabled ? "FAIL" : "off",
                "Email__Address and Email__Password are not set; LinkedIn alerts and applying by email need them");
            if (linkedIn.Enabled)
                _failures++;
            return;
        }

        var inbox = services.GetRequiredService<MailInbox>();
        await CheckAsync("Email", async () =>
        {
            await inbox.CheckLoginAsync(ct);
            await services.GetRequiredService<SmtpEmailSender>().CheckLoginAsync(ct);
            return $"{email.Address} signs in to {email.ImapHost} and {email.SmtpHost}";
        });

        if (linkedIn.Enabled)
            await CheckAsync("LinkedIn alerts", async () =>
            {
                var alerts = await inbox.ReadAsync(linkedIn.AlertSender, DateTimeOffset.UtcNow - linkedIn.Lookback, ct);
                var authentic = alerts.Count(a => inbox.IsAuthenticFrom(a, linkedIn.SenderDomain));
                if (alerts.Count > 0 && authentic == 0)
                    throw new InvalidOperationException(
                        $"none of {alerts.Count} alerts passes the sender check: {MailInbox.AuthServerAdvice(alerts[^1])}");
                return $"{alerts.Count} alerts from {linkedIn.AlertSender} in the last {linkedIn.Lookback.TotalDays:0} days, {authentic} pass the sender check";
            });
    }

    private Task CheckModelAsync(CancellationToken ct) => CheckAsync("Scoring model", async () =>
    {
        var name = services.GetRequiredService<IChatClient>().GetService<ChatClientMetadata>()?.DefaultModelId;
        var clock = Stopwatch.StartNew();
        var score = await services.GetRequiredService<JobScorer>().ScoreSampleAsync(ct);
        return $"{Options<ScoringOptions>().Provider} {name} scored a sample ad {score}/100 in {clock.Elapsed.TotalSeconds:0.0} s";
    });

    private async Task CheckBrowserAsync()
    {
        var pages = Options<LinkedPagesOptions>();
        if (!pages.UseBrowser)
        {
            Report("Browser", "off", "Fetching:LinkedPages:UseBrowser is false; pages that need a browser are skipped");
            return;
        }

        var renderer = services.GetRequiredService<PageRenderer>();
        await CheckAsync("Browser", async () =>
        {
            try
            {
                return await renderer.CheckAsync();
            }
            catch (PlaywrightException ex)
            {
                throw new InvalidOperationException(BrowserAdvice(ex.Message, renderer.Channel), ex);
            }
        });
    }

    // Playwright's message runs to many lines and suggests playwright.ps1, which install-browser replaces. On Linux,
    // missing system libraries show only in the browser's log inside it, under "browser has been closed".
    private static string BrowserAdvice(string error, string channel)
    {
        const string turnOff = "or set Fetching:LinkedPages:UseBrowser to false";
        if (error.Contains("error while loading shared libraries"))
            return "Chromium is missing system libraries; install them with " +
                   "`sudo \"$(command -v dotnet)\" release/JobFinder.dll install-browser --system-deps`, " + turnOff + ".";

        var reason = error.Split('\n')[0].Trim().TrimEnd('.');
        return channel == "chromium"
            ? $"{reason}. Run `dotnet release/JobFinder.dll install-browser`, {turnOff}."
            : $"{reason}. Install {channel}, or set Fetching:LinkedPages:BrowserChannel to chromium and run " +
              $"`dotnet release/JobFinder.dll install-browser`, {turnOff}.";
    }

    private T Options<T>() where T : class => services.GetRequiredService<IOptions<T>>().Value;

    private bool Check(string name, Func<string> check)
    {
        try
        {
            Report(name, "ok", check());
            return true;
        }
        catch (Exception ex) when (!_ct.IsCancellationRequested)
        {
            Report(name, "FAIL", ex.Message);
            _failures++;
            return false;
        }
    }

    private async Task CheckAsync(string name, Func<Task<string>> check)
    {
        try
        {
            Report(name, "ok", await check());
        }
        // Only Ctrl+C stops the checks; a timeout from the provider or Telegram is that check failing.
        catch (Exception ex) when (!_ct.IsCancellationRequested)
        {
            Report(name, "FAIL", ex.Message);
            _failures++;
        }
    }

    private static void Report(string name, string status, string detail) => Console.WriteLine($"{status,-5} {name}: {detail}");
}
