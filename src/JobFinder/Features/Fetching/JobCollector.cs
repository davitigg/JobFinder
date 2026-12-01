using System.Text.Json;
using JobFinder.Domain;
using JobFinder.Features.Fetching.Sources;
using JobFinder.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Polly;

namespace JobFinder.Features.Fetching;

public sealed class JobCollector(
    IEnumerable<IJobSource> sources,
    JobFinderDbContext db,
    IOptions<FetchingOptions> options,
    TimeProvider time,
    ILogger<JobCollector> logger)
{
    // Returns one line per source that failed, for the Telegram warning.
    public async Task<IReadOnlyList<string>> CollectAsync(int? maxNewPerSource, CancellationToken ct)
    {
        var problems = new List<string>();
        foreach (var source in sources.Where(s => s.IsEnabled))
        {
            try
            {
                if (await CollectFromAsync(source, maxNewPerSource ?? options.Value.MaxNewPerSource, ct) is { } problem)
                    problems.Add($"{source.Name}: {problem}");
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogError(ex, "{Source} fetch failed", source.Name);
                problems.Add($"{source.Name}: {ex.Message}");
            }
        }
        return problems;
    }

    private async Task<string?> CollectFromAsync(IJobSource source, int maxNew, CancellationToken ct)
    {
        var listings = await source.ListAsync(ct);
        var known = await db.Jobs.Where(j => j.Source == source.Name).ToDictionaryAsync(j => j.SourceId, j => j.PublishedOn, ct);
        var fresh = listings.Where(l => !known.TryGetValue(l.SourceId, out var publishedOn) || IsRelisted(l, publishedOn)).ToList();
        var relisted = fresh.Count(l => known.ContainsKey(l.SourceId));
        var batch = fresh.Take(maxNew).ToList();
        int saved = 0, failed = 0;

        foreach (var listing in batch)
        {
            try
            {
                var details = await source.GetDetailsAsync(listing, ct);
                if (known.ContainsKey(listing.SourceId))
                    await RelistAsync(source.Name, listing, details, ct);
                else
                    db.Jobs.Add(ToJob(source.Name, listing, details));
                await db.SaveChangesAsync(ct);
                saved++;
            }
            catch (Exception ex) when (ex is HttpRequestException or ExecutionRejectedException or FormatException or JsonException
                                       && !ct.IsCancellationRequested)
            {
                failed++;
                logger.LogWarning("{Source} job {SourceId} skipped, will retry next run: {Error}", source.Name, listing.SourceId, ex.Message);
            }
        }

        logger.LogInformation("{Source}: {Listed} listed, {New} new, {Relisted} relisted, {Saved} saved, {Failed} failed{Backlog}",
            source.Name, listings.Count, fresh.Count - relisted, relisted, saved, failed,
            fresh.Count > batch.Count ? $", {fresh.Count - batch.Count} left for the next run" : "");

        return failed > 0 && saved == 0 ? $"all {failed} new job pages failed to load" : null;
    }

    private bool IsRelisted(JobListing listing, DateOnly? storedPublishedOn) =>
        listing.PublishedOn is { } listed && storedPublishedOn is { } stored
        && listed.DayNumber - stored.DayNumber >= options.Value.RelistAfterDays;

    private async Task RelistAsync(string source, JobListing listing, JobDetails details, CancellationToken ct)
    {
        var job = await db.Jobs.SingleAsync(j => j.Source == source && j.SourceId == listing.SourceId, ct);
        job.Relist(
            listing.Title,
            details.Url ?? listing.Url,
            details.Description,
            time.GetUtcNow().UtcDateTime,
            listing.Company,
            listing.Location,
            listing.PublishedOn,
            listing.DeadlineOn);
    }

    private Job ToJob(string source, JobListing listing, JobDetails details) => Job.Create(
        source,
        listing.SourceId,
        listing.Title,
        details.Url ?? listing.Url,
        details.Description,
        time.GetUtcNow().UtcDateTime,
        listing.Company,
        listing.Location,
        listing.PublishedOn,
        listing.DeadlineOn);
}
