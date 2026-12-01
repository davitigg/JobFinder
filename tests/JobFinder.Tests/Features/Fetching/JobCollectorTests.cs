using JobFinder.Domain;
using JobFinder.Features.Fetching;
using JobFinder.Features.Fetching.Sources;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace JobFinder.Tests.Features.Fetching;

public sealed class JobCollectorTests : DatabaseTest
{
    private const int RelistAfterDays = 7;

    [Fact]
    public async Task Collect_AddsAJobItHasNotSeen()
    {
        await CollectAsync(Listing("1", TestJobs.Today));

        Assert.Equal("details of 1", (await Fresh().Jobs.SingleAsync()).Description);
    }

    [Fact]
    public async Task Collect_TreatsAJobRedatedByAtLeastTheRelistGapAsNew()
    {
        await SaveAsync(SentJob("1"));

        await CollectAsync(Listing("1", TestJobs.Today.AddDays(RelistAfterDays)));

        var job = await Fresh().Jobs.SingleAsync();
        Assert.Equal("details of 1", job.Description);
        Assert.Equal(TestJobs.Today.AddDays(RelistAfterDays), job.PublishedOn);
        Assert.Null(job.Assessment);
        Assert.Null(job.LinksCheckedAt);
        Assert.Null(job.NotifiedAt);
    }

    [Fact]
    public async Task Collect_LeavesAJobRedatedByLessThanTheRelistGap()
    {
        await SaveAsync(SentJob("1"));

        await CollectAsync(Listing("1", TestJobs.Today.AddDays(RelistAfterDays - 1)));

        var job = await Fresh().Jobs.SingleAsync();
        Assert.Equal("text", job.Description);
        Assert.NotNull(job.NotifiedAt);
    }

    private static Job SentJob(string id)
    {
        var job = TestJobs.Create(id);
        job.Assess(TestJobs.Assessment());
        job.CompleteLinkCheck(null, TestJobs.Now);
        job.MarkNotified(TestJobs.Now, cardMessageId: 1);
        return job;
    }

    private static JobListing Listing(string id, DateOnly publishedOn) =>
        new(id, ".NET Developer", "Hash Bank", $"https://example.ge/{id}", "Tbilisi", publishedOn, DeadlineOn: null);

    [Fact]
    public async Task Collect_SkipsADisabledSource()
    {
        await CollectFromAsync(new FakeSource([Listing("1", TestJobs.Today)], enabled: false));

        Assert.Empty(await Fresh().Jobs.ToListAsync());
    }

    private Task CollectAsync(params JobListing[] listings) => CollectFromAsync(new FakeSource(listings));

    private async Task CollectFromAsync(FakeSource source)
    {
        await using var db = Fresh();
        var options = Options.Create(new FetchingOptions { MaxNewPerSource = 25, RelistAfterDays = RelistAfterDays });
        var collector = new JobCollector([source], db, options, TimeProvider.System, NullLogger<JobCollector>.Instance);

        Assert.Empty(await collector.CollectAsync(options.Value.MaxNewPerSource, CancellationToken.None));
    }

    // Named like the real source, because TestJobs creates hr.ge jobs.
    private sealed class FakeSource(JobListing[] listings, bool enabled = true) : IJobSource
    {
        public string Name => "hr.ge";

        public bool IsEnabled => enabled;

        public Task<IReadOnlyList<JobListing>> ListAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<JobListing>>(listings);

        public Task<JobDetails> GetDetailsAsync(JobListing listing, CancellationToken ct) =>
            Task.FromResult(new JobDetails($"details of {listing.SourceId}"));
    }
}
