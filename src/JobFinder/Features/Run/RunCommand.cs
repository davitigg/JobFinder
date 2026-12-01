using JobFinder.Cli;
using JobFinder.Features.Alerts;
using JobFinder.Features.Fetching;
using JobFinder.Features.Fetching.LinkedPages;
using JobFinder.Features.Scoring;
using JobFinder.Infrastructure.Telegram;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JobFinder.Features.Run;

// The scheduled pipeline. Each step runs even when an earlier one had problems, so a broken source, an
// unreachable model or a bad setting never holds back the matches that are ready. Steps are resolved one
// at a time, because resolving one is where its settings are validated.
public sealed class RunCommand(IServiceProvider services, TelegramApi telegram, ProblemReporter reporter, ILogger<RunCommand> logger)
{
    public async Task<int> RunAsync(int? maxNewPerSource, CancellationToken ct)
    {
        telegram.EnsureConfigured();
        var problems = new List<string>();

        await StepAsync("fetching", async () =>
        {
            problems.AddRange(await services.GetRequiredService<JobCollector>().CollectAsync(maxNewPerSource, ct));
            await services.GetRequiredService<LinkFollower>().FollowAsync(ct);
        });
        await StepAsync("scoring", async () =>
        {
            if ((await services.GetRequiredService<JobScorer>().ScoreAsync(ct)).Problem is { } problem)
                problems.Add($"scoring: {problem}");
        });
        await StepAsync("sending", async () =>
        {
            if (!await services.GetRequiredService<JobNotifier>().NotifyAsync(ct))
                problems.Add("Telegram: not every match was sent; the rest go out next run");
        });

        await reporter.ReportAsync(problems, ct);
        return problems.Count == 0 ? ExitCode.Ok : ExitCode.Failed;

        async Task StepAsync(string step, Func<Task> run)
        {
            try
            {
                await run();
            }
            catch (OptionsValidationException ex)
            {
                problems.Add($"{step} skipped, invalid settings: {string.Join("; ", ex.Failures)}");
            }
            // A setting that can't be converted, such as "Enabled": "yes", fails while binding instead.
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogError(ex, "The {Step} step failed", step);
                problems.Add($"{step} failed: {ex.Message}");
            }
        }
    }
}
