using System.ComponentModel.DataAnnotations;

namespace JobFinder.Infrastructure.Http;

public sealed class HttpOptions
{
    public const string Section = "Http";

    [Required]
    public string UserAgent { get; set; } = "";
}
