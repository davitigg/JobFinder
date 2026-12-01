using JobFinder.Domain;
using JobFinder.Features.Applying;
using JobFinder.Infrastructure.Email;
using JobFinder.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace JobFinder.Tests.Features.Applying;

public sealed class ApplicationServiceTests : DatabaseTest, IDisposable
{
    private readonly string _profilePath = Path.GetTempFileName();
    private readonly string _cvPath = Path.GetTempFileName();
    private readonly FakeEmailSender _sender = new();

    public ApplicationServiceTests() => File.WriteAllText(_profilePath, "person:\n  name: Nino Beridze\n");

    public void Dispose()
    {
        File.Delete(_profilePath);
        File.Delete(_cvPath);
    }

    [Fact]
    public async Task Send_SendsADraftOnceAndRefusesASecondPress()
    {
        var draft = await DraftAsync();

        var first = await Service().SendAsync(draft.Id, CancellationToken.None);
        var second = await Service().SendAsync(draft.Id, CancellationToken.None);

        Assert.Equal((SendOutcome.Sent, SendOutcome.NotADraft), (first, second));
        var sent = Assert.Single(_sender.Sent);
        Assert.Equal(("hr@bank.ge", "Nino Beridze", _cvPath), (sent.To, sent.FromName, sent.AttachmentPath));
    }

    [Fact]
    public async Task Send_RecordsARefusalAsFailed()
    {
        var draft = await DraftAsync();
        _sender.Throw = new EmailNotSentException("bad password", new InvalidOperationException());

        var result = await Service().SendAsync(draft.Id, CancellationToken.None);

        Assert.Equal(SendOutcome.Failed, result);
        Assert.Equal((ApplicationStatus.Failed, "bad password"), await StatusAsync(draft.Id));
    }

    [Fact]
    public async Task Send_LeavesAnInterruptedSendAsSendingSoItIsNeverRetried()
    {
        var draft = await DraftAsync();
        _sender.Throw = new IOException("connection reset");

        var interrupted = await Service().SendAsync(draft.Id, CancellationToken.None);
        _sender.Throw = null;
        var retried = await Service().SendAsync(draft.Id, CancellationToken.None);

        Assert.Equal((SendOutcome.Unknown, SendOutcome.NotADraft), (interrupted, retried));
        Assert.Equal((ApplicationStatus.Sending, null), await StatusAsync(draft.Id));
    }

    [Fact]
    public async Task Cancel_StopsADraftFromBeingSent()
    {
        var draft = await DraftAsync();

        await Service().CancelAsync(draft.Id, CancellationToken.None);
        var result = await Service().SendAsync(draft.Id, CancellationToken.None);

        Assert.Equal(SendOutcome.NotADraft, result);
        Assert.Empty(_sender.Sent);
    }

    [Fact]
    public async Task Send_TicksTheJobAsAppliedButADraftDoesNot()
    {
        var sent = await DraftAsync("s");
        var drafted = await DraftAsync("d");

        await Service().SendAsync(sent.Id, CancellationToken.None);

        var applied = await Fresh().Jobs.ToDictionaryAsync(j => j.Id, j => j.AppliedAt);
        Assert.NotNull(applied[sent.JobId]);
        Assert.Null(applied[drafted.JobId]);
    }

    [Fact]
    public async Task ToggleApplied_TicksAndUnticksWithoutTouchingSentEmails()
    {
        var sent = await DraftAsync();
        await Service().SendAsync(sent.Id, CancellationToken.None);
        await using var db = Fresh();
        var job = await db.Jobs.SingleAsync();

        await Service(db).ToggleAppliedAsync(job, CancellationToken.None);
        var unticked = (await Fresh().Jobs.SingleAsync()).AppliedAt;
        await Service(db).ToggleAppliedAsync(job, CancellationToken.None);

        Assert.Null(unticked);
        Assert.NotNull((await Fresh().Jobs.SingleAsync()).AppliedAt);
        Assert.Equal(ApplicationStatus.Sent, (await Fresh().Applications.SingleAsync()).Status);
    }

    private async Task<JobApplication> DraftAsync(string sourceId = "1")
    {
        var job = TestJobs.Create(sourceId);
        job.Assess(TestJobs.Assessment(applyEmail: "hr@bank.ge", position: "Developer", language: "en"));
        await SaveAsync(job);
        return await Service().DraftAsync(job, CancellationToken.None);
    }

    private async Task<(ApplicationStatus, string?)> StatusAsync(long id)
    {
        var application = await Fresh().Applications.SingleAsync(a => a.Id == id);
        return (application.Status, application.Error);
    }

    // A fresh context per call, as the listener has one scope per button press.
    private ApplicationService Service(JobFinderDbContext? db = null) => new(
        db ?? Fresh(),
        _sender,
        Options.Create(new ApplyingOptions
        {
            CvPath = _cvPath,
            ProfilePath = _profilePath,
            DefaultLanguage = "en",
            Templates = new() { ["en"] = "CV for the {position} position." },
        }),
        TimeProvider.System,
        NullLogger<ApplicationService>.Instance);
}
