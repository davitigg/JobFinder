using System.ComponentModel.DataAnnotations;

namespace JobFinder.Features.Fetching;

public sealed class FetchingOptions
{
    public const string Section = "Fetching";

    [Range(1, int.MaxValue)]
    public int MaxNewPerSource { get; set; }

    // A known job whose publish date moves forward by at least this many days was relisted. A smaller
    // shift is an edit, or LinkedIn repeating a job in the next alert.
    [Range(1, 365)]
    public int RelistAfterDays { get; set; }
}
