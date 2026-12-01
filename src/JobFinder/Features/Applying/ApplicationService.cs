using JobFinder.Domain;
using JobFinder.Infrastructure.Email;
using JobFinder.Infrastructure.Persistence;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JobFinder.Features.Applying;

public enum SendOutcome
{
    Sent,
    Failed,
    Unknown,
    NotADraft,
}

public sealed class ApplicationService(
    JobFinderDbContext db,
    IEmailSender email,
    IOptions<ApplyingOptions> options,
    TimeProvider time,
    ILogger<ApplicationService> logger)
{
    private readonly ApplyingOptions _options = options.Value;

    public string CvPath => Path.GetFullPath(_options.CvPath);

    public async Task<JobApplication> DraftAsync(Job job, CancellationToken ct)
    {
        var composed = ApplicationComposer.Compose(job, _options);

        var application = JobApplication.Draft(job.Id, composed.To, composed.Subject, composed.Body, time.GetUtcNow().UtcDateTime);
        db.Applications.Add(application);
        await db.SaveChangesAsync(ct);
        return application;
    }

    public async Task ToggleAppliedAsync(Job job, CancellationToken ct)
    {
        job.ToggleApplied(time.GetUtcNow().UtcDateTime);
        await db.SaveChangesAsync(ct);
    }

    // Each draft goes out at most once. "Sending" is saved before contacting the mail server, so a crash or a
    // second press can never send it again; an interrupted send stays "Sending" for you to check.
    public async Task<SendOutcome> SendAsync(long applicationId, CancellationToken ct)
    {
        var application = await db.Applications.FindAsync([applicationId], ct);
        if (application is not { Status: ApplicationStatus.Draft })
            return SendOutcome.NotADraft;

        var profile = await CandidateProfile.LoadAsync(_options.ProfilePath, ct);
        application.StartSending();
        await db.SaveChangesAsync(ct);

        try
        {
            await email.SendAsync(new OutgoingEmail(profile.Name, application.To, application.Subject, application.Body, CvPath), ct);
        }
        catch (EmailNotSentException ex)
        {
            application.MarkFailed(ex.Message);
            await db.SaveChangesAsync(CancellationToken.None);
            return SendOutcome.Failed;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Sending application {Id} was cut off; it may or may not have gone out", application.Id);
            return SendOutcome.Unknown;
        }

        var sentAt = time.GetUtcNow().UtcDateTime;
        application.MarkSent(sentAt);
        if (await db.Jobs.FindAsync([application.JobId], CancellationToken.None) is { } job)
            job.MarkApplied(sentAt);
        await db.SaveChangesAsync(CancellationToken.None);
        return SendOutcome.Sent;
    }

    // Only a draft can be cancelled; anything further along is left as it is.
    public async Task CancelAsync(long applicationId, CancellationToken ct)
    {
        if (await db.Applications.FindAsync([applicationId], ct) is not { Status: ApplicationStatus.Draft } application)
            return;

        application.Cancel();
        await db.SaveChangesAsync(ct);
    }
}
