using JobFinder.Domain;
using JobFinder.Features.Applying;
using JobFinder.Features.Scoring.Models;
using JobFinder.Infrastructure.Persistence;
using JobFinder.Infrastructure.Persistence.Queries;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JobFinder.Features.Scoring;

// Problem is set when scoring stopped early because the model or the profile was unavailable; the jobs
// left unscored are tried again next run.
public sealed record ScoringResult(int Scored, int Failed, int SetAside, string? Problem = null);

// Scores pending jobs in batches. A job whose entry fails the checks is asked about once more with its
// problems listed. A reply that can't be used at all, or a request the model turns down, says nothing
// about which job caused it, so those jobs are asked about one at a time. A job that still fails counts a
// failed run (Job.ScoreFailures); a model that can't be reached stops the run and blames no job.
public sealed class JobScorer(
    JobFinderDbContext db,
    IChatClient model,
    IOptions<ScoringOptions> scoring,
    IOptions<ApplyingOptions> applying,
    TimeProvider time,
    ILogger<JobScorer> logger)
{
    private readonly ScoringOptions _options = scoring.Value;
    private readonly ApplyingOptions _applying = applying.Value;

    // Until one job is assessed, failures may be the model's or its settings' fault (a provider rejecting
    // every request, say), so they are reported instead of charged to the jobs.
    private bool _assessedAny;

    private IReadOnlyCollection<string> Languages => _applying.Templates.Keys;

    public async Task<ScoringResult> ScoreAsync(CancellationToken ct)
    {
        string instructions;
        try
        {
            instructions = await InstructionsAsync(ct);
        }
        catch (IOException ex)
        {
            return new ScoringResult(0, 0, 0, $"could not read the profile: {ex.Message}");
        }

        var attempted = new HashSet<long>();
        int scored = 0, failed = 0, setAside = 0;

        while (true)
        {
            var skip = attempted.ToArray();
            var pending = await db.Jobs.Pending(_options.MaxFailedRuns)
                .Where(j => !skip.Contains(j.Id))
                .Take(_options.BatchSize)
                .ToListAsync(ct);
            if (pending.Count == 0)
                break;

            var fits = Fit(pending.Select(j => PendingJob.From(j, _options.MaxDescriptionChars)), _options.MaxBatchChars).Select(j => j.Id).ToHashSet();
            var batch = pending.Where(j => fits.Contains(j.Id)).ToList();
            attempted.UnionWith(fits);

            Dictionary<long, IReadOnlyList<string>> problems;
            try
            {
                problems = await ScoreJobsAsync(instructions, batch, previousProblems: null, ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                // Entries that passed before the failure are kept; the failure is not the jobs' fault.
                await db.SaveChangesAsync(ct);
                logger.LogError(ex, "Scoring stopped: the model failed");
                return new ScoringResult(scored, failed, setAside, $"the scoring model failed: {ex.Message}");
            }

            if (problems.Count > 0 && !_assessedAny)
            {
                var reason = problems.Values.First()[0];
                logger.LogError("Scoring stopped: no reply this run was usable: {Reason}", reason);
                return new ScoringResult(scored, failed, setAside, $"the model gave no usable reply, so no job was blamed: {reason}");
            }

            foreach (var (id, jobProblems) in problems)
            {
                var job = batch.Single(j => j.Id == id);
                job.RecordScoreFailure();
                var giveUp = job.ScoreFailures >= _options.MaxFailedRuns;
                logger.LogWarning("Job {JobId} could not be scored{SetAside}: {Problems}",
                    id, giveUp ? " and is set aside" : ", will retry next run", string.Join("; ", jobProblems));
                if (giveUp)
                    setAside++;
            }

            await db.SaveChangesAsync(ct);
            scored += batch.Count - problems.Count;
            failed += problems.Count;
        }

        logger.LogInformation("Scored {Scored} jobs, {Failed} failed, {SetAside} set aside", scored, failed, setAside);
        return new ScoringResult(scored, failed, setAside);
    }

    // Scores a made-up ad through the real instructions and schema, for `doctor`: it shows whether the
    // model answers in the required format and whether the profile fits its context window.
    public async Task<int> ScoreSampleAsync(CancellationToken ct)
    {
        var sample = Job.Create("sample", "1", "Software Developer", "https://example.com/jobs/1",
            "We are hiring a software developer to build and maintain our web services. Apply on our website.", time.GetUtcNow().UtcDateTime);
        var check = await AskAsync(await InstructionsAsync(ct), [sample], previousProblems: null, ct);

        if (check.Unreadable is { } reason)
            throw new ScoringModelException(reason);
        if (check.Problems.Count > 0)
            throw new ScoringModelException(string.Join("; ", check.Problems.Values.SelectMany(p => p)));
        return check.Assessments.Values.Single().Score;
    }

    private async Task<string> InstructionsAsync(CancellationToken ct) =>
        ScoringPrompt.Instructions(await File.ReadAllTextAsync(_applying.ProfilePath, ct), Languages, _applying.DefaultLanguage, _options.ReplyLanguage);

    // Assesses the jobs that pass and returns the problems of those that still fail.
    private async Task<Dictionary<long, IReadOnlyList<string>>> ScoreJobsAsync(
        string instructions, IReadOnlyList<Job> jobs, IReadOnlyDictionary<long, IReadOnlyList<string>>? previousProblems, CancellationToken ct)
    {
        var check = await AskAsync(instructions, jobs, previousProblems, ct);

        if (check.Unreadable is { } reason)
        {
            if (jobs.Count > 1)
            {
                logger.LogWarning("Scoring {Count} jobs one at a time: {Reason}", jobs.Count, reason);
                var each = new Dictionary<long, IReadOnlyList<string>>();
                foreach (var job in jobs)
                {
                    foreach (var (id, problems) in await ScoreJobsAsync(instructions, [job], previousProblems: null, ct))
                        each[id] = problems;
                }
                return each;
            }

            IReadOnlyDictionary<long, IReadOnlyList<string>> unreadable = new Dictionary<long, IReadOnlyList<string>> { [jobs[0].Id] = [reason] };
            return previousProblems is null
                ? await ScoreJobsAsync(instructions, jobs, unreadable, ct)
                : unreadable.ToDictionary();
        }

        if (check.Problems.Count == 0 || previousProblems is not null)
            return check.Problems.ToDictionary();

        var again = jobs.Where(j => check.Problems.ContainsKey(j.Id)).ToList();
        return await ScoreJobsAsync(instructions, again, check.Problems, ct);
    }

    private async Task<ReplyCheck> AskAsync(
        string instructions, IReadOnlyList<Job> jobs, IReadOnlyDictionary<long, IReadOnlyList<string>>? previousProblems, CancellationToken ct)
    {
        var pending = jobs.Select(j => PendingJob.From(j, _options.MaxDescriptionChars)).ToList();
        var request = previousProblems is null ? ScoringPrompt.Jobs(pending) : ScoringPrompt.Retry(pending, previousProblems);

        ChatResponse response;
        try
        {
            response = await model.GetResponseAsync([new(ChatRole.System, instructions), new(ChatRole.User, request)], RequestOptions(), ct);
        }
        catch (ScoringRejectedException ex)
        {
            return ReplyCheck.Failed($"the model turned the request down: {ex.Message}");
        }

        if (response.FinishReason == ChatFinishReason.Length)
            return ReplyCheck.Failed("the reply was cut off at the model's output limit");
        if (response.FinishReason == ChatFinishReason.ContentFilter)
            return ReplyCheck.Failed("the provider's content filter stopped the reply");

        var check = ScoringReply.Check(response.Text, jobs.ToDictionary(j => j.Id), Languages, time.GetUtcNow().UtcDateTime);
        foreach (var ignored in check.Ignored)
            logger.LogWarning("Ignored part of the model's reply: {Entry}", ignored);
        foreach (var (id, assessment) in check.Assessments)
        {
            jobs.Single(j => j.Id == id).Assess(assessment);
            _assessedAny = true;
        }

        return check;
    }

    private ChatOptions RequestOptions() => new()
    {
        ResponseFormat = ChatResponseFormat.ForJsonSchema(ScoringReply.Schema(Languages), "job_scores"),
        // Sent as json_schema "strict" by the OpenAI-compatible client; Anthropic's endpoint accepts nothing else.
        AdditionalProperties = new() { ["strict"] = true },
    };

    // Whatever doesn't fit waits for the next batch; the first job always fits.
    internal static List<PendingJob> Fit(IEnumerable<PendingJob> jobs, int maxChars)
    {
        var batch = new List<PendingJob>();
        var chars = 0;
        foreach (var job in jobs)
        {
            chars += ScoringPrompt.Serialize([job]).Length;
            if (batch.Count > 0 && chars > maxChars)
                break;
            batch.Add(job);
        }
        return batch;
    }
}
