using JobFinder.Domain;
using Microsoft.EntityFrameworkCore;

namespace JobFinder.Infrastructure.Persistence.Queries;

public sealed record SourceStats(string Source, int Total, int Pending, int SetAside, int Matches, int Notified);

public static class JobQueries
{
    public static IQueryable<Job> Pending(this IQueryable<Job> jobs, int maxFailedRuns) =>
        jobs.Where(j => j.Assessment == null && j.ScoreFailures < maxFailedRuns).OrderBy(j => j.Id);

    public static IQueryable<Job> NeedingLinkCheck(this IQueryable<Job> jobs) =>
        jobs.Where(j => j.LinksCheckedAt == null).OrderBy(j => j.Id);

    // fetchedSince lets a lowered threshold surface recent jobs that missed it, without resending stale ones.
    public static IQueryable<Job> Notifiable(this IQueryable<Job> jobs, int threshold, DateOnly today, DateTime fetchedSince) =>
        jobs.Where(j => j.NotifiedAt == null
                        && j.Assessment != null
                        && j.Assessment.Eligible
                        && j.Assessment.Score >= threshold
                        && (j.DeadlineOn == null || j.DeadlineOn >= today)
                        && j.FetchedAt >= fetchedSince)
            .OrderByDescending(j => j.Assessment!.Score)
            .ThenBy(j => j.Id);

    // Grouped in memory: EF can't translate owned-type null checks inside SQL aggregates,
    // and the per-job flags are a few hundred small rows.
    public static async Task<List<SourceStats>> StatsBySourceAsync(this IQueryable<Job> jobs, int threshold, int maxFailedRuns, CancellationToken ct)
    {
        var flags = await jobs
            .Select(j => new
            {
                j.Source,
                IsUnscored = j.Assessment == null,
                IsSetAside = j.ScoreFailures >= maxFailedRuns,
                IsMatch = j.Assessment != null && j.Assessment.Eligible && j.Assessment.Score >= threshold,
                IsSent = j.NotifiedAt != null,
            })
            .ToListAsync(ct);

        return flags
            .GroupBy(j => j.Source)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => new SourceStats(
                g.Key,
                g.Count(),
                g.Count(j => j.IsUnscored && !j.IsSetAside),
                g.Count(j => j.IsUnscored && j.IsSetAside),
                g.Count(j => j.IsMatch),
                g.Count(j => j.IsSent)))
            .ToList();
    }
}
