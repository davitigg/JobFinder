using System.Globalization;
using JobFinder.Infrastructure;
using JobFinder.Infrastructure.Http;
using Microsoft.Extensions.Options;

namespace JobFinder.Features.Fetching.Sources.JobsGe;

public sealed class JobsGeSource(HttpClient http, IOptions<JobsGeOptions> options, TimeProvider time) : IJobSource
{
    private readonly JobsGeOptions _options = options.Value;
    private readonly Throttle _throttle = new(options.Value.RequestDelay, time);

    public string Name => "jobs.ge";

    public bool IsEnabled => _options.Enabled;

    public async Task<IReadOnlyList<JobListing>> ListAsync(CancellationToken ct)
    {
        var html = await GetAsync(new Uri(_options.BaseUrl, string.Format(CultureInfo.InvariantCulture, _options.ListingPath, _options.CategoryId)), ct);
        var listings = JobsGeParser.ParseListing(html, time.LocalToday(), JobPageUrl);
        return listings.Count > 0 ? listings : throw new FormatException("the IT listing returned 0 jobs; the page layout may have changed");
    }

    // Most ads are Georgian, so the Georgian page is tried first; English ads are one hop away.
    public async Task<JobDetails> GetDetailsAsync(JobListing listing, CancellationToken ct)
    {
        var ad = JobsGeParser.ParseAd(await GetAsync(new Uri(listing.Url), ct), _options.BaseUrl);
        if (ad.FullTextUrl is null)
            return new JobDetails(ad.Text);

        var fullText = JobsGeParser.ParseAd(await GetAsync(ad.FullTextUrl, ct), _options.BaseUrl);
        return new JobDetails(fullText.Text, ad.FullTextUrl.ToString());
    }

    private Uri JobPageUrl(string id) =>
        new(_options.BaseUrl, string.Format(CultureInfo.InvariantCulture, _options.JobPagePath, id));

    private async Task<string> GetAsync(Uri url, CancellationToken ct)
    {
        await _throttle.WaitAsync(ct);
        return await http.GetStringAsync(url, ct);
    }
}
