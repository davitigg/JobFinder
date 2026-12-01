namespace JobFinder.Domain;

public sealed class Job
{
    private Job()
    {
    }

    public long Id { get; private set; }

    public string Source { get; private set; } = "";

    public string SourceId { get; private set; } = "";

    public string Title { get; private set; } = "";

    public string? Company { get; private set; }

    public string Url { get; private set; } = "";

    public string? Location { get; private set; }

    public DateOnly? PublishedOn { get; private set; }

    public DateOnly? DeadlineOn { get; private set; }

    public string Description { get; private set; } = "";

    public DateTime FetchedAt { get; private set; }

    public DateTime? LinksCheckedAt { get; private set; }

    public DateTime? NotifiedAt { get; private set; }

    // The Telegram message of this job's latest card, so the card can be updated after applying.
    public long? CardMessageId { get; private set; }

    // When you last applied, by email or on the site. It survives a relisting, so a relisted card shows it.
    public DateTime? AppliedAt { get; private set; }

    public Assessment? Assessment { get; private set; }

    // Runs whose model replies for this job never passed validation. Past Scoring:MaxFailedRuns the job
    // is set aside, so one ad the model can't handle doesn't cost a model call on every run.
    public int ScoreFailures { get; private set; }

    public static Job Create(
        string source,
        string sourceId,
        string title,
        string url,
        string description,
        DateTime fetchedAt,
        string? company = null,
        string? location = null,
        DateOnly? publishedOn = null,
        DateOnly? deadlineOn = null) => new()
    {
        Source = source,
        SourceId = sourceId,
        Title = title,
        Url = url,
        Description = description,
        FetchedAt = fetchedAt,
        Company = company,
        Location = location,
        PublishedOn = publishedOn,
        DeadlineOn = deadlineOn,
    };

    public void Assess(Assessment assessment) => (Assessment, ScoreFailures) = (assessment, 0);

    public void RecordScoreFailure() => ScoreFailures++;

    public void MarkNotified(DateTime at, long cardMessageId) => (NotifiedAt, CardMessageId) = (at, cardMessageId);

    public void MarkApplied(DateTime at) => AppliedAt = at;

    // The card's checkbox: unticking only changes this note; an email already sent stays sent.
    public void ToggleApplied(DateTime at) => AppliedAt = AppliedAt is null ? at : null;

    // A relisted ad may have changed, so it is link-checked, scored and sent again like a new job.
    public void Relist(
        string title,
        string url,
        string description,
        DateTime fetchedAt,
        string? company,
        string? location,
        DateOnly? publishedOn,
        DateOnly? deadlineOn)
    {
        (Title, Url, Description, FetchedAt) = (title, url, description, fetchedAt);
        (Company, Location, PublishedOn, DeadlineOn) = (company, location, publishedOn, deadlineOn);
        LinksCheckedAt = null;
        NotifiedAt = null;
        Assessment = null;
        ScoreFailures = 0;
    }

    // Text from the linked hiring page changes what the scorer knows, so an unsent job is scored again.
    public void CompleteLinkCheck(string? linkedPagesText, DateTime at)
    {
        LinksCheckedAt = at;
        if (linkedPagesText is null)
            return;

        Description += "\n\n" + linkedPagesText;
        if (NotifiedAt is null)
            (Assessment, ScoreFailures) = (null, 0);
    }
}
