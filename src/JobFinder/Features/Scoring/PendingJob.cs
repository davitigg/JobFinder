using JobFinder.Domain;

namespace JobFinder.Features.Scoring;

// What the scoring agent reads from `pending`.
public sealed record PendingJob(
    long Id,
    string Source,
    string Title,
    string? Company,
    string? Location,
    DateOnly? Published,
    DateOnly? Deadline,
    string Url,
    string Description)
{
    public static PendingJob From(Job job, int maxDescriptionChars) => new(
        job.Id,
        job.Source,
        job.Title,
        job.Company,
        job.Location,
        job.PublishedOn,
        job.DeadlineOn,
        job.Url,
        job.Description.Length > maxDescriptionChars ? job.Description[..maxDescriptionChars] + "\n[truncated]" : job.Description);
}
