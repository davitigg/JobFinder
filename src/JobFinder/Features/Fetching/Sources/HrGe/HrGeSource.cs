using System.Globalization;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using JobFinder.Infrastructure.Html;
using JobFinder.Infrastructure.Http;
using Microsoft.Extensions.Options;

namespace JobFinder.Features.Fetching.Sources.HrGe;

public sealed class HrGeSource(HttpClient http, IOptions<HrGeOptions> options, TimeProvider time) : IJobSource
{
    // The search endpoint takes the PascalCase body the hr.ge site itself sends.
    private static readonly JsonSerializerOptions PascalCase = new();

    private readonly HrGeOptions _options = options.Value;
    private readonly Throttle _throttle = new(options.Value.RequestDelay, time);

    public string Name => "hr.ge";

    public bool IsEnabled => _options.Enabled;

    public async Task<IReadOnlyList<JobListing>> ListAsync(CancellationToken ct)
    {
        var listings = new List<JobListing>();

        for (var start = 0; ; start += _options.PageSize)
        {
            await _throttle.WaitAsync(ct);
            var request = new HrGeSearchRequest(start, _options.PageSize, _options.SpecializationCodes);
            using var response = await http.PostAsJsonAsync("announcement-search", request, PascalCase, ct);
            response.EnsureSuccessStatusCode();

            var page = (await response.Content.ReadFromJsonAsync<HrGeSearchResponse>(ct))?.Data?.Announcements
                ?? throw new FormatException("hr.ge search response has no data.announcements");

            listings.AddRange(page.Items.Select(ToListing));
            if (page.Items.Count < _options.PageSize || start + _options.PageSize >= page.TotalCount)
                return listings.Count > 0 ? listings : throw new FormatException("the IT search returned 0 jobs; the API may have changed");
        }
    }

    public async Task<JobDetails> GetDetailsAsync(JobListing listing, CancellationToken ct)
    {
        await _throttle.WaitAsync(ct);
        var detail = (await http.GetFromJsonAsync<HrGeDetailResponse>($"announcement/{listing.SourceId}", ct))?.Data?.Announcement
            ?? throw new FormatException($"hr.ge announcement {listing.SourceId} has no data.announcement");

        return new JobDetails(Describe(detail));
    }

    private JobListing ToListing(HrGeAnnouncement item)
    {
        var location = item.Locations is { Count: > 0 } ? string.Join(", ", item.Locations) : null;
        if (item.IsWorkFromHome)
            location = location is null ? "Remote" : location + " (remote possible)";

        return new JobListing(
            item.AnnouncementId.ToString(CultureInfo.InvariantCulture),
            item.Title.Trim(),
            item.IsAnonymous ? null : item.CustomerName?.Trim(),
            string.Format(CultureInfo.InvariantCulture, _options.JobPageUrl, item.AnnouncementId),
            location,
            item.PublishDate is { } published ? DateOnly.FromDateTime(published) : null,
            item.DeadlineDate is { } deadline ? DateOnly.FromDateTime(deadline) : null);
    }

    private static string Describe(HrGeAnnouncementDetail detail)
    {
        var sb = new StringBuilder(HtmlText.FromHtml(detail.Description)).Append("\n\n");

        if (detail.HideSalary != true && Salary(detail) is { } salary)
            sb.Append($"Salary: {salary}\n");
        if (detail.IsWorkFromHome)
            sb.Append("Work from home: yes\n");
        if (detail.Languages is { Count: > 0 })
            sb.Append($"Languages: {string.Join(", ", detail.Languages)}\n");
        if (!string.IsNullOrWhiteSpace(detail.ApplicationDetails?.Email))
            sb.Append($"Apply by email: {detail.ApplicationDetails.Email}\n");
        if ((detail.ApplicationDetails?.ApplicationUrl ?? detail.ApplicationDetails?.WebsiteUrl) is { Length: > 0 } applyUrl)
            sb.Append($"Apply at: {applyUrl}\n");

        return sb.ToString().Trim();
    }

    // The API sends no currency; hr.ge displays these amounts in lari.
    private static string? Salary(HrGeAnnouncementDetail detail) => (detail.SalaryFrom, detail.SalaryTo) switch
    {
        ({ } from, { } to) => $"{from}–{to} GEL",
        ({ } from, null) => $"from {from} GEL",
        (null, { } to) => $"up to {to} GEL",
        _ => null,
    };
}
