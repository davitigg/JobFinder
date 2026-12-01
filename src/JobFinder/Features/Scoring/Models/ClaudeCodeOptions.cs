using System.ComponentModel.DataAnnotations;

namespace JobFinder.Features.Scoring.Models;

public sealed class ClaudeCodeOptions
{
    public const string Section = "Scoring:ClaudeCode";

    // "claude" when it is on PATH, otherwise the full path to the executable.
    [Required]
    public string Command { get; set; } = "";

    // An alias such as "sonnet" or a full model name.
    [Required]
    public string Model { get; set; } = "";

    // low, medium, high, xhigh or max; empty leaves Claude Code's default.
    public string Effort { get; set; } = "";

    [Range(typeof(TimeSpan), "00:00:10", "01:00:00")]
    public TimeSpan Timeout { get; set; }
}
