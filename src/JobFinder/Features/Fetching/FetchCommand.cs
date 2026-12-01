using JobFinder.Cli;
using JobFinder.Features.Alerts;
using JobFinder.Features.Fetching.LinkedPages;

namespace JobFinder.Features.Fetching;

public sealed class FetchCommand(JobCollector collector, LinkFollower links, ProblemReporter problems)
{
    public async Task<int> RunAsync(int? maxNewPerSource, CancellationToken ct)
    {
        var found = await collector.CollectAsync(maxNewPerSource, ct);
        await links.FollowAsync(ct);

        await problems.ReportAsync(found, ct);
        return found.Count == 0 ? ExitCode.Ok : ExitCode.Failed;
    }
}
