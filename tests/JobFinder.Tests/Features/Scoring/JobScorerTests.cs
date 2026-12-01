using System.Text.Json;
using System.Text.RegularExpressions;
using JobFinder.Features.Applying;
using JobFinder.Features.Scoring;
using JobFinder.Features.Scoring.Models;
using JobFinder.Infrastructure.Persistence;
using JobFinder.Infrastructure.Persistence.Queries;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace JobFinder.Tests.Features.Scoring;

public sealed partial class JobScorerTests : DatabaseTest, IDisposable
{
    private const int MaxFailedRuns = 2;

    private readonly string _profilePath = Path.GetTempFileName();

    public JobScorerTests() => File.WriteAllText(_profilePath, "person:\n  name: Test Candidate\n");

    public void Dispose() => File.Delete(_profilePath);

    [Fact]
    public async Task Score_SavesTheAssessmentsOfABatch()
    {
        await SaveAsync(TestJobs.Create("a"), TestJobs.Create("b"));
        var model = new FakeModel(ids => Reply(ids, id => Entry(id, score: 70)));

        var result = await ScoreAsync(model);

        Assert.Equal(new ScoringResult(2, 0, 0), result);
        Assert.Single(model.Requests);
        Assert.All(await Fresh().Jobs.ToListAsync(), job => Assert.Equal(70, job.Assessment!.Score));
    }

    [Fact]
    public async Task Score_AsksAgainOnlyAboutTheJobsThatFailedWithTheirProblems()
    {
        await SaveAsync(TestJobs.Create("a"), TestJobs.Create("b"));
        var model = new FakeModel(
            ids => Reply(ids, id => Entry(id, score: id == 2 ? 101 : 70)),
            ids => Reply(ids, id => Entry(id, score: 60)));

        await ScoreAsync(model);

        Assert.Contains("- id 2: score must be 0-100", model.Requests[1]);
        Assert.Equal([2L], Ids(model.Requests[1]));
        Assert.Equal([70, 60], await Fresh().Jobs.OrderBy(j => j.Id).Select(j => j.Assessment!.Score).ToListAsync());
    }

    // One ad that spoils the whole reply must not cost the other jobs in its batch a failed run.
    [Fact]
    public async Task Score_SplitsAnUnreadableBatchAndChargesOnlyTheJobThatFailsAlone()
    {
        await SaveAsync(TestJobs.Create("a"), TestJobs.Create("b"));
        var model = new FakeModel(ids => ids.Count > 1 || ids[0] == 2 ? "not JSON" : Reply(ids, id => Entry(id, score: 70)));

        var result = await ScoreAsync(model);

        Assert.Equal(new ScoringResult(1, 1, 0), result);
        var jobs = await Fresh().Jobs.OrderBy(j => j.Id).ToListAsync();
        Assert.Equal([(70, 0), (-1, 1)], jobs.Select(j => (j.Assessment?.Score ?? -1, j.ScoreFailures)));
    }

    [Fact]
    public async Task Score_SplitsABatchTheModelTurnsDown()
    {
        await SaveAsync(TestJobs.Create("a"), TestJobs.Create("b"));
        var model = new FakeModel(ids => ids.Count > 1
            ? throw new ScoringRejectedException("refusal")
            : Reply(ids, id => Entry(id, score: 70)));

        Assert.Equal(new ScoringResult(2, 0, 0), await ScoreAsync(model));
    }

    [Fact]
    public async Task Score_SplitsABatchWhoseReplyWasCutOff()
    {
        await SaveAsync(TestJobs.Create("a"), TestJobs.Create("b"));
        var model = new FakeModel(ids => Reply(ids, id => Entry(id, score: 70))) { CutOff = ids => ids.Count > 1 };

        Assert.Equal(new ScoringResult(2, 0, 0), await ScoreAsync(model));
        Assert.Equal(3, model.Requests.Count);
    }

    [Fact]
    public async Task Score_SetsAJobAsideAfterItFailsInMaxFailedRuns()
    {
        await SaveAsync(TestJobs.Create("bad"), TestJobs.Create("good"));
        var model = new FakeModel(ids => ids.Contains(1) ? "not JSON" : Reply(ids, id => Entry(id, score: 70)));

        var first = await ScoreAsync(model);
        await SaveAsync(TestJobs.Create("new"));
        var second = await ScoreAsync(model);
        var third = await ScoreAsync(model);

        Assert.Equal(new ScoringResult(1, 1, 0), first);
        Assert.Equal(new ScoringResult(1, 1, 1), second);
        Assert.Equal(new ScoringResult(0, 0, 0), third);
        Assert.Empty(await Fresh().Jobs.Pending(MaxFailedRuns).ToListAsync());
    }

    // Until something is scored, failures may be the model's or its settings' fault, such as a provider
    // that rejects every request.
    [Fact]
    public async Task Score_BlamesNoJobWhenNoReplyIsUsable()
    {
        await SaveAsync(TestJobs.Create("a"), TestJobs.Create("b"));

        var result = await ScoreAsync(new FakeModel(_ => throw new ScoringRejectedException("400 response_format is not supported")));

        Assert.StartsWith("the model gave no usable reply", result.Problem);
        Assert.All(await Fresh().Jobs.ToListAsync(), job => Assert.Equal(0, job.ScoreFailures));
    }

    [Fact]
    public async Task Score_SplitsABatchWhoseReplyMentionsNoneOfItsJobs()
    {
        await SaveAsync(TestJobs.Create("a"), TestJobs.Create("b"));
        var model = new FakeModel(ids => ids.Count > 1 ? """{"scores": []}""" : Reply(ids, id => Entry(id, score: 70)));

        Assert.Equal(new ScoringResult(2, 0, 0), await ScoreAsync(model));
    }

    [Fact]
    public async Task Score_StopsWithoutBlamingTheJobsWhenTheModelFails()
    {
        await SaveAsync(TestJobs.Create("a"));
        var model = new FakeModel(_ => throw new HttpRequestException("connection refused"));

        var result = await ScoreAsync(model);

        Assert.Equal("the scoring model failed: connection refused", result.Problem);
        var job = await Fresh().Jobs.SingleAsync();
        Assert.Equal((0, null), (job.ScoreFailures, job.Assessment));
    }

    [Fact]
    public void Fit_LeavesForTheNextBatchWhatWouldPassTheLimit()
    {
        var jobs = new[] { Pending("1", 10_000), Pending("2", 10_000), Pending("3", 10_000) };

        Assert.Equal([1L, 2L], JobScorer.Fit(jobs, maxChars: 24_000).Select(j => j.Id));
    }

    [Fact]
    public void Fit_AlwaysTakesTheFirstJob() =>
        Assert.Single(JobScorer.Fit([Pending("1", 10_000)], maxChars: 5_000));

    private async Task<ScoringResult> ScoreAsync(IChatClient model)
    {
        await using var db = Fresh();
        var scorer = new JobScorer(
            db,
            model,
            Options.Create(new ScoringOptions { BatchSize = 15, MaxDescriptionChars = 10_000, MaxBatchChars = 60_000, MaxFailedRuns = MaxFailedRuns, ReplyLanguage = "English" }),
            Options.Create(new ApplyingOptions { ProfilePath = _profilePath, DefaultLanguage = "en", Templates = new() { ["en"] = "{position}" } }),
            TimeProvider.System,
            NullLogger<JobScorer>.Instance);
        return await scorer.ScoreAsync(CancellationToken.None);
    }

    private static PendingJob Pending(string id, int descriptionChars) =>
        PendingJob.From(TestJobs.Create(id, description: new string('x', descriptionChars)), maxDescriptionChars: 10_000) with { Id = long.Parse(id) };

    private static string Reply(IEnumerable<long> ids, Func<long, ScoreEntry> entry) =>
        JsonSerializer.Serialize(new { scores = ids.Select(entry) }, JsonSerializerOptions.Web);

    private static ScoreEntry Entry(long id, int score) =>
        new(id, score, Eligible: true, Title: "Developer", Domain: "", Stack: [], Workplace: "", Salary: "",
            Requirements: "", Strengths: "", Gaps: "", ApplyEmail: "", Position: "Developer", Language: "en", Subject: "");

    private static List<long> Ids(string request) => JobId().Matches(request).Select(m => long.Parse(m.Groups[1].Value)).ToList();

    [GeneratedRegex("\"id\":(\\d+)")]
    private static partial Regex JobId();

    // Answers each request from the ids of the jobs in it; the last answer repeats.
    private sealed class FakeModel(params Func<IReadOnlyList<long>, string>[] answers) : IChatClient
    {
        public List<string> Requests { get; } = [];

        public Func<IReadOnlyList<long>, bool> CutOff { get; init; } = _ => false;

        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            var request = messages.Last().Text;
            Requests.Add(request);
            var ids = Ids(request);
            var answer = answers[Math.Min(Requests.Count, answers.Length) - 1](ids);
            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, answer))
            {
                FinishReason = CutOff(ids) ? ChatFinishReason.Length : ChatFinishReason.Stop,
            });
        }

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }
}
