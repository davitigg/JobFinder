using System.ComponentModel.DataAnnotations;

namespace JobFinder.Features.Scoring;

public enum ScoringProvider
{
    ClaudeCode,
    OpenAiCompatible,
}

public sealed class ScoringOptions
{
    public const string Section = "Scoring";

    public ScoringProvider Provider { get; set; }

    // Jobs per model request. 1 scores every job on its own, so text in one ad can't sway another job's score.
    [Range(1, 100)]
    public int BatchSize { get; set; }

    // Keeps one runaway posting from filling the request.
    [Range(1, int.MaxValue)]
    public int MaxDescriptionChars { get; set; }

    // Job text per request; the first job always goes in. Lower it for models with a small context window.
    [Range(1, int.MaxValue)]
    public int MaxBatchChars { get; set; }

    [Range(1, 100)]
    public int MaxFailedRuns { get; set; }

    // The language the card text (title, requirements, strengths, gaps) is written in.
    [Required]
    public string ReplyLanguage { get; set; } = "";

    // When set, each request to the model and its reply are saved here as a text file. They hold your
    // profile, so keep the folder under data/, which git ignores.
    public string LogFolder { get; set; } = "";
}
