using System.ComponentModel.DataAnnotations;

namespace JobFinder.Features.Fetching.Sources.HrGe;

public sealed class HrGeOptions
{
    public const string Section = "Fetching:HrGe";

    public bool Enabled { get; set; }

    [Required]
    public Uri ApiBaseUrl { get; set; } = null!;

    // Format string; {0} is the announcement id.
    [Required]
    public string JobPageUrl { get; set; } = "";

    // hr.ge specialization codes to search, as in the site's specialization filter; 738 is "Information technology".
    [MinLength(1)]
    public string[] SpecializationCodes { get; set; } = [];

    [Range(1, 500)]
    public int PageSize { get; set; }

    public TimeSpan RequestDelay { get; set; }
}
