using JobFinder.Cli;
using JobFinder.Features.Scoring;
using JobFinder.Infrastructure.Persistence;
using JobFinder.Infrastructure.Persistence.Queries;
using Microsoft.Extensions.Options;

namespace JobFinder.Features.Admin;

public sealed class StatsCommand(JobFinderDbContext db, IOptions<ScoringOptions> scoring)
{
    public async Task<int> RunAsync(CancellationToken ct)
    {
        var threshold = await db.GetThresholdAsync(ct);
        var stats = await db.Jobs.StatsBySourceAsync(threshold, scoring.Value.MaxFailedRuns, ct);

        Console.WriteLine($"Threshold: {threshold}");
        Console.WriteLine($"{"Source",-10} {"Total",6} {"Pending",8} {"Set aside",10} {"Matches",8} {"Sent",6}");
        foreach (var s in stats)
            Console.WriteLine($"{s.Source,-10} {s.Total,6} {s.Pending,8} {s.SetAside,10} {s.Matches,8} {s.Notified,6}");

        return ExitCode.Ok;
    }
}
