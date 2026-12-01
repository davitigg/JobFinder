using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace JobFinder.Features.Scoring;

public static class ScoringPrompt
{
    // Georgian and other non-Latin text stays readable instead of \u escapes, which also costs fewer tokens.
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private static readonly Lazy<string> Template = new(() =>
    {
        using var stream = typeof(ScoringPrompt).Assembly.GetManifestResourceStream("score-jobs.txt")
            ?? throw new InvalidOperationException("The score-jobs.txt resource is missing from the build.");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    });

    // The profile goes in last, so text in it is never taken for a placeholder.
    public static string Instructions(string profileYaml, IEnumerable<string> languages, string defaultLanguage, string replyLanguage) =>
        Template.Value
            .Replace("{{languages}}", string.Join(", ", languages))
            .Replace("{{defaultLanguage}}", defaultLanguage)
            .Replace("{{replyLanguage}}", replyLanguage)
            .Replace("{{profile}}", profileYaml.Trim());

    public static string Jobs(IEnumerable<PendingJob> jobs) => "Score these jobs:\n" + Serialize(jobs);

    public static string Retry(IEnumerable<PendingJob> jobs, IReadOnlyDictionary<long, IReadOnlyList<string>> problems)
    {
        var text = new StringBuilder("A previous reply for these jobs had the problems below. Score them again and fix the problems:\n");
        foreach (var (id, jobProblems) in problems.OrderBy(p => p.Key))
            text.Append($"- id {id}: {string.Join("; ", jobProblems)}\n");
        return text.Append('\n').Append(Serialize(jobs)).ToString();
    }

    internal static string Serialize(IEnumerable<PendingJob> jobs) => JsonSerializer.Serialize(jobs, Json);
}
