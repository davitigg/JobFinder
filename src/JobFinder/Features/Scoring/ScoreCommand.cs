using JobFinder.Cli;
using JobFinder.Features.Alerts;

namespace JobFinder.Features.Scoring;

public sealed class ScoreCommand(JobScorer scorer, ProblemReporter problems)
{
    public async Task<int> RunAsync(CancellationToken ct)
    {
        var result = await scorer.ScoreAsync(ct);
        if (result.Problem is null)
            return ExitCode.Ok;

        await problems.ReportAsync([$"scoring: {result.Problem}"], ct);
        return ExitCode.Failed;
    }
}
