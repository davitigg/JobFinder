namespace JobFinder.Features.Fetching.Sources;

public interface IJobSource
{
    string Name { get; }

    bool IsEnabled { get; }

    Task<IReadOnlyList<JobListing>> ListAsync(CancellationToken ct);

    Task<JobDetails> GetDetailsAsync(JobListing listing, CancellationToken ct);
}

public sealed record JobListing(
    string SourceId,
    string Title,
    string? Company,
    string Url,
    string? Location,
    DateOnly? PublishedOn,
    DateOnly? DeadlineOn,
    // Set by sources whose listing already holds the whole job, such as an alert email.
    JobDetails? Details = null);

// Url replaces the listing's link when the full text lives on a different page.
public sealed record JobDetails(string Description, string? Url = null);
