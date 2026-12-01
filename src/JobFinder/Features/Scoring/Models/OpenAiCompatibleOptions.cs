using System.ComponentModel.DataAnnotations;

namespace JobFinder.Features.Scoring.Models;

public sealed class OpenAiCompatibleOptions
{
    public const string Section = "Scoring:OpenAiCompatible";

    // The base URL before /chat/completions, e.g. https://api.openai.com/v1 or http://localhost:11434/v1.
    [Required]
    public Uri Endpoint { get; set; } = null!;

    public string Model { get; set; } = "";

    // Secret: set in .env as Scoring__OpenAiCompatible__ApiKey. Local servers need none.
    public string? ApiKey { get; set; }

    [Range(typeof(TimeSpan), "00:00:10", "01:00:00")]
    public TimeSpan Timeout { get; set; }

    // Asks the server to enforce the reply's JSON schema. Turn it off for servers that reject response_format json_schema.
    public bool StructuredOutput { get; set; } = true;
}
