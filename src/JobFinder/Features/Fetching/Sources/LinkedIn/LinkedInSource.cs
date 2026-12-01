using System.Globalization;
using JobFinder.Infrastructure.Email;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;

namespace JobFinder.Features.Fetching.Sources.LinkedIn;

// Jobs come from LinkedIn's alert emails in your mailbox. LinkedIn itself is never fetched: its terms forbid
// automated access, so a job holds only what the alert shows.
public sealed class LinkedInSource(
    MailInbox inbox,
    IOptions<LinkedInOptions> options,
    TimeProvider time,
    ILogger<LinkedInSource> logger) : IJobSource
{
    private readonly LinkedInOptions _options = options.Value;

    public string Name => "LinkedIn";

    public bool IsEnabled => _options.Enabled;

    public async Task<IReadOnlyList<JobListing>> ListAsync(CancellationToken ct)
    {
        if (!inbox.IsConfigured)
            throw new InvalidOperationException("LinkedIn is turned on, but Email__Address and Email__Password are not set");

        var emails = await inbox.ReadAsync(_options.AlertSender, time.GetUtcNow() - _options.Lookback, ct);
        var listings = new Dictionary<string, JobListing>();
        int authentic = 0, unparsed = 0;

        // Oldest first, so a job keeps the date of the newest alert that showed it; that date is how a relisting shows up.
        foreach (var email in emails.OrderBy(e => e.Date))
        {
            if (!inbox.IsAuthenticFrom(email, _options.SenderDomain))
            {
                logger.LogWarning("Ignored \"{Subject}\": it claims to be from {Sender} but failed the sender check",
                    email.Subject, _options.AlertSender);
                continue;
            }

            authentic++;
            var html = email.HtmlBody ?? "";
            var jobs = LinkedInAlertParser.Parse(html);
            // The same sender also sends notices without jobs, such as the confirmation of a new alert.
            if (jobs.Count == 0 && html.Contains("/jobs/view/", StringComparison.OrdinalIgnoreCase))
                unparsed++;
            foreach (var job in jobs)
                listings[job.JobId] = ToListing(job, email);
        }

        if (emails.Count > 0 && authentic == 0)
            throw new FormatException(
                $"all {emails.Count} LinkedIn emails failed the sender check, so Email:AuthServer ({inbox.AuthServer}) is likely wrong: " +
                MailInbox.AuthServerAdvice(emails[^1]));
        if (unparsed > 0 && listings.Count == 0)
            throw new FormatException($"{unparsed} LinkedIn alerts link to jobs the parser could not read; the alert format may have changed");

        return [.. listings.Values];
    }

    public Task<JobDetails> GetDetailsAsync(JobListing listing, CancellationToken ct) =>
        Task.FromResult(listing.Details ?? throw new InvalidOperationException("LinkedIn listings carry their details"));

    private JobListing ToListing(LinkedInAlertJob job, MimeMessage email) => new(
        job.JobId,
        job.Title,
        job.Company,
        string.Format(CultureInfo.InvariantCulture, _options.JobPageUrl, job.JobId),
        job.Location,
        DateOnly.FromDateTime(email.Date.UtcDateTime),
        DeadlineOn: null,
        new JobDetails(job.Text));
}
