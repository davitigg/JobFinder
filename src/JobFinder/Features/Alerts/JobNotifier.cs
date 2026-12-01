using JobFinder.Infrastructure;
using JobFinder.Infrastructure.Persistence;
using JobFinder.Infrastructure.Persistence.Queries;
using JobFinder.Infrastructure.Telegram;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Polly;

namespace JobFinder.Features.Alerts;

public sealed class JobNotifier(
    JobFinderDbContext db,
    TelegramApi telegram,
    IOptions<AlertOptions> options,
    TimeProvider time,
    ILogger<JobNotifier> logger)
{
    private readonly AlertOptions _options = options.Value;

    public async Task<bool> NotifyAsync(CancellationToken ct)
    {
        var threshold = await db.GetThresholdAsync(ct);
        var today = time.LocalToday();
        var fetchedSince = time.GetUtcNow().UtcDateTime - _options.NotifyWindow;
        var matches = await db.Jobs.Notifiable(threshold, today, fetchedSince).ToListAsync(ct);

        var sent = 0;
        foreach (var job in matches)
        {
            long cardMessageId;
            try
            {
                var card = JobCard.Format(job, job.Assessment!, JobCard.AppliedOn(job.AppliedAt, time));
                cardMessageId = await telegram.SendAsync(card, ct);
            }
            catch (Exception ex) when (ex is TelegramException or HttpRequestException or ExecutionRejectedException && !ct.IsCancellationRequested)
            {
                logger.LogError("Telegram send failed after {Sent} of {Total}; the rest will be retried next run: {Error}",
                    sent, matches.Count, ex.Message);
                return false;
            }

            // Marked after sending: a crash in between means a duplicate message rather than a missed job.
            job.MarkNotified(time.GetUtcNow().UtcDateTime, cardMessageId);
            await db.SaveChangesAsync(ct);
            sent++;
            await Task.Delay(_options.SendDelay, time, ct);
        }

        logger.LogInformation("Sent {Sent} jobs (threshold {Threshold}).", sent, threshold);
        return true;
    }
}
