using JobFinder.Infrastructure.Persistence;
using JobFinder.Infrastructure.Persistence.Queries;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Playwright;
using Polly;

namespace JobFinder.Features.Fetching.LinkedPages;

// Linked pages vary too much to be worth a Telegram warning: failures are logged and not retried.
public sealed class LinkFollower(
    JobFinderDbContext db,
    LinkPicker picker,
    LinkedPageReader reader,
    IOptions<LinkedPagesOptions> options,
    TimeProvider time,
    ILogger<LinkFollower> logger)
{
    public async Task FollowAsync(CancellationToken ct)
    {
        var jobs = await db.Jobs.NeedingLinkCheck().Take(options.Value.MaxJobsPerRun).ToListAsync(ct);
        int enriched = 0, failedPages = 0;

        foreach (var job in jobs)
        {
            var pages = new List<string>();
            foreach (var link in picker.Pick(job.Description))
            {
                try
                {
                    if (await reader.ReadAsync(link, ct) is { } text)
                        pages.Add($"--- Linked page: {link} ---\n{text}");
                }
                catch (Exception ex) when (ex is HttpRequestException or ExecutionRejectedException or TaskCanceledException
                                               or PlaywrightException or TimeoutException
                                           && !ct.IsCancellationRequested)
                {
                    failedPages++;
                    logger.LogWarning("Job {JobId}: could not read {Url}: {Error}", job.Id, link, ex.Message);
                }
            }

            job.CompleteLinkCheck(pages.Count > 0 ? string.Join("\n\n", pages) : null, time.GetUtcNow().UtcDateTime);
            await db.SaveChangesAsync(ct);
            if (pages.Count > 0)
                enriched++;
        }

        if (jobs.Count > 0)
            logger.LogInformation("Links: checked {Checked} jobs, added linked pages to {Enriched}, {Failed} pages failed",
                jobs.Count, enriched, failedPages);
    }
}
