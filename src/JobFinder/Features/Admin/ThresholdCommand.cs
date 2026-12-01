using JobFinder.Cli;
using JobFinder.Infrastructure.Persistence;
using JobFinder.Infrastructure.Persistence.Queries;
using Microsoft.Extensions.Logging;

namespace JobFinder.Features.Admin;

public sealed class ThresholdCommand(JobFinderDbContext db, ILogger<ThresholdCommand> logger)
{
    public async Task<int> RunAsync(int? newThreshold, CancellationToken ct)
    {
        if (newThreshold is not { } threshold)
        {
            Console.WriteLine(await db.GetThresholdAsync(ct));
            return ExitCode.Ok;
        }

        await db.SetThresholdAsync(threshold, ct);
        logger.LogInformation("Threshold set to {Threshold}.", threshold);
        return ExitCode.Ok;
    }
}
