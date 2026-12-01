namespace JobFinder.Domain;

public enum ApplicationStatus
{
    Draft,

    // Left in this state if sending was cut off midway: the email may or may not have gone out,
    // so it is never retried automatically.
    Sending,

    Sent,

    // The mail server refused it or could not be reached; nothing went out.
    Failed,

    Cancelled,
}

// An application email from draft to sent. Applying on a site is recorded on the job instead (Job.AppliedAt).
public sealed class JobApplication
{
    private JobApplication()
    {
    }

    public long Id { get; private set; }

    public long JobId { get; private set; }

    public ApplicationStatus Status { get; private set; }

    public string To { get; private set; } = "";

    public string Subject { get; private set; } = "";

    public string Body { get; private set; } = "";

    public DateTime CreatedAt { get; private set; }

    public DateTime? SentAt { get; private set; }

    public string? Error { get; private set; }

    public static JobApplication Draft(long jobId, string to, string subject, string body, DateTime at) => new()
    {
        JobId = jobId,
        Status = ApplicationStatus.Draft,
        To = to,
        Subject = subject,
        Body = body,
        CreatedAt = at,
    };

    public void StartSending() => Status = Status == ApplicationStatus.Draft
        ? ApplicationStatus.Sending
        : throw new InvalidOperationException($"Application {Id} is {Status}, not a draft.");

    public void MarkSent(DateTime at) => (Status, SentAt) = Status == ApplicationStatus.Sending
        ? (ApplicationStatus.Sent, at)
        : throw new InvalidOperationException($"Application {Id} is {Status}, not sending.");

    public void MarkFailed(string error) => (Status, Error) = Status == ApplicationStatus.Sending
        ? (ApplicationStatus.Failed, error)
        : throw new InvalidOperationException($"Application {Id} is {Status}, not sending.");

    public void Cancel() => Status = Status == ApplicationStatus.Draft
        ? ApplicationStatus.Cancelled
        : throw new InvalidOperationException($"Application {Id} is {Status}, not a draft.");
}
