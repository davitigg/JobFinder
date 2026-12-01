using JobFinder.Domain;

namespace JobFinder.Tests.Domain;

public class JobTests
{
    [Fact]
    public void CompleteLinkCheck_AppendsTheLinkedPageAndAsksForANewScore()
    {
        var job = TestJobs.Create();
        job.Assess(TestJobs.Assessment());

        job.CompleteLinkCheck("--- Linked page: https://x.ge ---\nrequirements", TestJobs.Now);

        Assert.Equal("text\n\n--- Linked page: https://x.ge ---\nrequirements", job.Description);
        Assert.Null(job.Assessment);
        Assert.Equal(TestJobs.Now, job.LinksCheckedAt);
    }

    [Fact]
    public void CompleteLinkCheck_KeepsTheScoreOfAJobAlreadySent()
    {
        var job = TestJobs.Create();
        job.Assess(TestJobs.Assessment());
        job.MarkNotified(TestJobs.Now, cardMessageId: 1);

        job.CompleteLinkCheck("linked page", TestJobs.Now);

        Assert.NotNull(job.Assessment);
        Assert.EndsWith("linked page", job.Description);
    }

    [Fact]
    public void NewTextOrAScoreClearsTheFailedRuns()
    {
        Job Failed()
        {
            var job = TestJobs.Create();
            job.RecordScoreFailure();
            return job;
        }

        var linked = Failed();
        linked.CompleteLinkCheck("linked page", TestJobs.Now);
        var relisted = Failed();
        relisted.Relist("t", "u", "d", TestJobs.Now, null, null, null, null);
        var scored = Failed();
        scored.Assess(TestJobs.Assessment());

        Assert.Equal([0, 0, 0], new[] { linked, relisted, scored }.Select(j => j.ScoreFailures));
    }

    [Fact]
    public void CompleteLinkCheck_WithNothingFoundOnlyRecordsTheCheck()
    {
        var job = TestJobs.Create();
        job.Assess(TestJobs.Assessment());

        job.CompleteLinkCheck(null, TestJobs.Now);

        Assert.Equal("text", job.Description);
        Assert.NotNull(job.Assessment);
        Assert.Equal(TestJobs.Now, job.LinksCheckedAt);
    }
}
