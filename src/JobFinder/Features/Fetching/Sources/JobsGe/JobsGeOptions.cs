using System.ComponentModel.DataAnnotations;

namespace JobFinder.Features.Fetching.Sources.JobsGe;

public sealed class JobsGeOptions
{
    public const string Section = "Fetching:JobsGe";

    public bool Enabled { get; set; }

    [Required]
    public Uri BaseUrl { get; set; } = null!;

    // Format string relative to BaseUrl; {0} is CategoryId.
    [Required]
    public string ListingPath { get; set; } = "";

    // The cid parameter of a jobs.ge category page; 6 is "IT/Programming".
    [Range(1, int.MaxValue)]
    public int CategoryId { get; set; }

    // Format string relative to BaseUrl; {0} is the job id. The Georgian page holds most ads' full text.
    [Required]
    public string JobPagePath { get; set; } = "";

    // jobs.ge robots.txt asks for Crawl-delay: 5.
    public TimeSpan RequestDelay { get; set; }
}
