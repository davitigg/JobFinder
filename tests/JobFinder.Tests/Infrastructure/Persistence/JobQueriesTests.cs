using JobFinder.Domain;
using JobFinder.Infrastructure.Persistence.Queries;
using Microsoft.EntityFrameworkCore;

namespace JobFinder.Tests.Infrastructure.Persistence;

public sealed class JobQueriesTests : DatabaseTest
{
    private static readonly DateTime FetchedSince = TestJobs.Now.AddDays(-30);

    [Fact]
    public async Task Pending_ReturnsUnscoredJobsThatAreNotSetAside()
    {
        var scored = TestJobs.Create("1");
        scored.Assess(TestJobs.Assessment());
        await SaveAsync(scored, TestJobs.Create("2"), FailedRuns("3", 1), FailedRuns("4", 2));

        var pending = await Fresh().Jobs.Pending(maxFailedRuns: 2).Select(j => j.SourceId).ToListAsync();

        Assert.Equal(["2", "3"], pending);
    }

    [Fact]
    public async Task Notifiable_ReturnsUnsentEligibleCurrentJobsAtOrAboveTheThreshold()
    {
        await SaveAsync(
            Scored("match", 50),
            Scored("below", 49),
            Scored("ineligible", 90, eligible: false),
            Scored("expired", 90, deadline: TestJobs.Today.AddDays(-1)),
            Scored("stale", 90, fetchedAt: FetchedSince.AddDays(-1)),
            Scored("sent", 90, notified: true),
            TestJobs.Create("unscored"));

        var notifiable = await Fresh().Jobs.Notifiable(50, TestJobs.Today, FetchedSince).Select(j => j.SourceId).ToListAsync();

        Assert.Equal(["match"], notifiable);
    }

    [Fact]
    public async Task Assessment_RoundTripsTheStackList()
    {
        await SaveAsync(Scored("1", 70));

        var assessment = (await Fresh().Jobs.SingleAsync()).Assessment!;

        Assert.Equal([".NET", "SQL Server"], assessment.Stack);
        Assert.Equal(70, assessment.Score);
    }

    [Fact]
    public async Task StatsBySource_CountsTotalsPendingSetAsideMatchesAndSent()
    {
        await SaveAsync(
            Scored("1", 80, notified: true),
            Scored("2", 30),
            TestJobs.Create("3"),
            FailedRuns("5", 2),
            TestJobs.Create("4", source: "jobs.ge"));

        var stats = await Fresh().Jobs.StatsBySourceAsync(50, maxFailedRuns: 2, CancellationToken.None);

        Assert.Equal([new SourceStats("hr.ge", 4, 1, 1, 1, 1), new SourceStats("jobs.ge", 1, 1, 0, 0, 0)], stats);
    }

    [Fact]
    public async Task Threshold_DefaultsAndPersists()
    {
        Assert.Equal(ThresholdSetting.Default, await Db.GetThresholdAsync(CancellationToken.None));

        await Db.SetThresholdAsync(65, CancellationToken.None);
        await Db.SetThresholdAsync(70, CancellationToken.None);

        Assert.Equal(70, await Fresh().GetThresholdAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Database_RejectsAScoreOutsideZeroToHundred()
    {
        Db.Jobs.Add(Scored("1", 101));

        await Assert.ThrowsAsync<DbUpdateException>(() => Db.SaveChangesAsync());
    }

    private static Job FailedRuns(string id, int runs)
    {
        var job = TestJobs.Create(id);
        for (var i = 0; i < runs; i++)
            job.RecordScoreFailure();
        return job;
    }

    private static Job Scored(string id, int score, bool eligible = true, DateOnly? deadline = null, DateTime? fetchedAt = null, bool notified = false)
    {
        var job = TestJobs.Create(id, deadline: deadline, fetchedAt: fetchedAt);
        job.Assess(TestJobs.Assessment(score, eligible));
        if (notified)
            job.MarkNotified(TestJobs.Now, cardMessageId: 1);
        return job;
    }
}
