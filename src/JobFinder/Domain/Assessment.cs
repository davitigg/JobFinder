namespace JobFinder.Domain;

// The scoring agent's verdict on a job. Owned by Job; a job without one is waiting to be scored.
public sealed class Assessment
{
    public const int MaxStackItems = 3;

    public required int Score { get; init; }

    public required bool Eligible { get; init; }

    public required DateTime AssessedAt { get; init; }

    // The title as the card shows it: tidied and in Scoring:ReplyLanguage. Job.Title keeps the ad's own.
    public string Title { get; init; } = "";

    public string Domain { get; init; } = "";

    public List<string> Stack { get; init; } = [];

    public string Workplace { get; init; } = "";

    // Display only; never part of the score.
    public string Salary { get; init; } = "";

    public string Requirements { get; init; } = "";

    public string Strengths { get; init; } = "";

    public string Gaps { get; init; } = "";

    // Empty when the ad has you apply on its site instead.
    public string ApplyEmail { get; init; } = "";

    // The position as the ad itself writes it, in the ad's language.
    public required string Position { get; init; }

    // The language code of the application template to use, one of Applying:Templates' keys.
    public required string Language { get; init; }

    // Set only when the ad asks for a particular subject line.
    public string Subject { get; init; } = "";
}
