using JobFinder.Infrastructure.Telegram;
using Microsoft.Extensions.Logging;
using Polly;

namespace JobFinder.Features.Alerts;

// Scheduled runs have no one watching the console, so their problems also go to Telegram.
public sealed class ProblemReporter(TelegramApi telegram, ILogger<ProblemReporter> logger)
{
    public async Task ReportAsync(IReadOnlyCollection<string> problems, CancellationToken ct)
    {
        if (problems.Count == 0 || !telegram.IsConfigured)
            return;

        try
        {
            await telegram.SendAsync(new TelegramMessage("⚠️ " + TelegramHtml.Escape("JobFinder problems:\n" + string.Join("\n", problems))), ct);
        }
        catch (Exception ex) when (ex is TelegramException or HttpRequestException or ExecutionRejectedException && !ct.IsCancellationRequested)
        {
            logger.LogWarning("Could not send the problems to Telegram: {Error}", ex.Message);
        }
    }
}
