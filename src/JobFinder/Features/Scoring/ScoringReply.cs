using System.Net.Mail;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using JobFinder.Domain;

namespace JobFinder.Features.Scoring;

// One entry of the model's reply. Every field is nullable because the reply is checked, not trusted.
public sealed record ScoreEntry(
    long? Id,
    int? Score,
    bool? Eligible,
    string? Title,
    string? Domain,
    List<string?>? Stack,
    string? Workplace,
    string? Salary,
    string? Requirements,
    string? Strengths,
    string? Gaps,
    string? ApplyEmail,
    string? Position,
    string? Language,
    string? Subject);

// Unreadable is set when the reply as a whole can't be used, so no job can be blamed for it. Otherwise
// Problems are keyed by job id so those jobs can be asked about again, and Ignored lists entries for jobs
// that were not in the request: text in one ad may try to score another.
public sealed record ReplyCheck(
    IReadOnlyDictionary<long, Assessment> Assessments,
    IReadOnlyDictionary<long, IReadOnlyList<string>> Problems,
    IReadOnlyList<string> Ignored,
    string? Unreadable = null)
{
    public static ReplyCheck Failed(string reason) =>
        new(new Dictionary<long, Assessment>(), new Dictionary<long, IReadOnlyList<string>>(), [], reason);
}

public static class ScoringReply
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static readonly JsonReaderOptions Reader = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    // Keeps a card well under Telegram's 4,096-character message limit, whatever an ad talks the model into.
    private static readonly (string Name, Func<ScoreEntry, string?> Value, int Max)[] TextFields =
    [
        ("title", e => e.Title, 150),
        ("domain", e => e.Domain, 60),
        ("workplace", e => e.Workplace, 100),
        ("salary", e => e.Salary, 100),
        ("requirements", e => e.Requirements, 600),
        ("strengths", e => e.Strengths, 400),
        ("gaps", e => e.Gaps, 400),
        ("applyEmail", e => e.ApplyEmail, 254),
        ("position", e => e.Position, 200),
        ("subject", e => e.Subject, 250),
    ];

    private const int MaxStackItemChars = 40;

    // Enforced by providers that support structured output; for the rest it is a format to follow.
    public static JsonElement Schema(IEnumerable<string> languages)
    {
        var properties = new JsonObject
        {
            ["id"] = new JsonObject { ["type"] = "integer" },
            ["score"] = new JsonObject { ["type"] = "integer" },
            ["eligible"] = new JsonObject { ["type"] = "boolean" },
            ["stack"] = new JsonObject { ["type"] = "array", ["items"] = new JsonObject { ["type"] = "string" } },
            ["language"] = new JsonObject { ["type"] = "string", ["enum"] = new JsonArray([.. languages.Select(l => (JsonNode)l)]) },
        };
        foreach (var (name, _, _) in TextFields)
            properties[name] = new JsonObject { ["type"] = "string" };

        var entry = new JsonObject
        {
            ["type"] = "object",
            ["properties"] = properties,
            ["required"] = new JsonArray([.. properties.Select(p => (JsonNode)p.Key)]),
            ["additionalProperties"] = false,
        };
        var schema = new JsonObject
        {
            ["type"] = "object",
            ["properties"] = new JsonObject { ["scores"] = new JsonObject { ["type"] = "array", ["items"] = entry } },
            ["required"] = new JsonArray("scores"),
            ["additionalProperties"] = false,
        };
        return JsonSerializer.SerializeToElement(schema);
    }

    // Finds {"scores": [...]}, as the schema asks, or a bare array of entries, wherever it sits in the reply:
    // models sometimes wrap it in a code fence or a sentence, which may hold brackets of its own.
    public static JsonArray Parse(string reply)
    {
        var bytes = Encoding.UTF8.GetBytes(reply);
        for (var start = 0; start < bytes.Length; start++)
        {
            if (bytes[start] is not ((byte)'{' or (byte)'['))
                continue;

            JsonNode? root;
            try
            {
                var reader = new Utf8JsonReader(bytes.AsSpan(start), Reader);
                root = JsonNode.Parse(ref reader);
                // Never look inside a value that parsed: a nested array is not the reply.
                start += (int)reader.BytesConsumed - 1;
            }
            catch (JsonException)
            {
                // Not JSON here, such as "[as asked]" in a sentence before the reply.
                continue;
            }

            if ((root is JsonObject obj ? obj["scores"] : root) is JsonArray scores && scores.All(e => e is null or JsonObject))
                return scores;
        }

        throw new JsonException("the reply holds no \"scores\" array");
    }

    public static ReplyCheck Check(string reply, IReadOnlyDictionary<long, Job> batch, IReadOnlyCollection<string> languages, DateTime assessedAt)
    {
        JsonArray entries;
        try
        {
            entries = Parse(reply);
        }
        catch (JsonException ex)
        {
            return ReplyCheck.Failed($"the reply was not valid JSON ({ex.Message})");
        }

        var assessments = new Dictionary<long, Assessment>();
        var problems = new Dictionary<long, List<string>>();
        var ignored = new List<string>();

        foreach (var node in entries)
        {
            ScoreEntry? entry;
            try
            {
                entry = node?.Deserialize<ScoreEntry>(Json);
            }
            catch (JsonException ex)
            {
                // A field of the wrong type, such as "eligible": "yes", is that job's problem alone.
                if (IdOf(node) is { } unreadable && batch.ContainsKey(unreadable))
                    Fail(unreadable, [$"a field has the wrong type ({ex.Message})"]);
                else
                    ignored.Add("an entry that could not be read");
                continue;
            }

            if (entry?.Id is not { } id || !batch.TryGetValue(id, out var job))
            {
                ignored.Add(entry?.Id is { } other ? $"id {other} was not in the request" : "an entry without an id");
                continue;
            }

            var entryProblems = Problems(entry, job, languages).ToList();
            if (assessments.ContainsKey(id) || problems.ContainsKey(id))
                entryProblems.Add("scored more than once");

            if (entryProblems.Count > 0)
                Fail(id, entryProblems);
            else
                assessments[id] = ToAssessment(entry, assessedAt);
        }

        // Nothing in the reply was about these jobs, so no job can be blamed for it.
        if (assessments.Count == 0 && problems.Count == 0)
            return ReplyCheck.Failed("the reply had no entry for any job in the request") with { Ignored = ignored };

        foreach (var id in batch.Keys.Where(id => !assessments.ContainsKey(id) && !problems.ContainsKey(id)))
            problems[id] = ["the reply had no entry for it"];

        return new ReplyCheck(assessments, problems.ToDictionary(p => p.Key, p => (IReadOnlyList<string>)p.Value), ignored);

        void Fail(long id, List<string> reasons)
        {
            assessments.Remove(id);
            problems[id] = problems.TryGetValue(id, out var earlier) ? [.. earlier, .. reasons] : reasons;
        }
    }

    private static long? IdOf(JsonNode? entry) =>
        entry is JsonObject obj && obj["id"] is JsonValue id && id.TryGetValue<long>(out var value) ? value : null;

    private static IEnumerable<string> Problems(ScoreEntry entry, Job job, IReadOnlyCollection<string> languages)
    {
        var stack = CleanStack(entry.Stack);
        if (entry.Score is not (>= 0 and <= 100)) yield return "score must be 0-100";
        if (entry.Eligible is null) yield return "missing eligible";
        if (stack.Count > Assessment.MaxStackItems) yield return $"stack has {stack.Count} items, keep the {Assessment.MaxStackItems} most important";
        if (stack.Any(item => item.Length > MaxStackItemChars)) yield return $"stack items must be names of at most {MaxStackItemChars} characters";
        if (string.IsNullOrWhiteSpace(entry.Position)) yield return "missing position";
        if (entry.Language is not { } language || !languages.Contains(language)) yield return $"language must be one of {string.Join(", ", languages)}";

        foreach (var (name, value, max) in TextFields)
        {
            if (Clean(value(entry)).Length > max)
                yield return $"{name} is {Clean(value(entry)).Length} characters, keep it under {max}";
        }

        // An address the model invented, or was steered to by text in another ad, never reaches a draft.
        if (Clean(entry.ApplyEmail) is { Length: > 0 } email)
        {
            if (!IsPlainAddress(email))
                yield return $"applyEmail \"{email}\" is not one email address";
            else if (!job.Description.Contains(email, StringComparison.OrdinalIgnoreCase))
                yield return $"applyEmail \"{email}\" is not written in the ad; copy it exactly or leave it empty";
        }
    }

    private static Assessment ToAssessment(ScoreEntry entry, DateTime assessedAt) => new()
    {
        Score = entry.Score!.Value,
        Eligible = entry.Eligible!.Value,
        AssessedAt = assessedAt,
        Title = Clean(entry.Title),
        Domain = Clean(entry.Domain),
        Stack = CleanStack(entry.Stack),
        Workplace = Clean(entry.Workplace),
        Salary = Clean(entry.Salary),
        Requirements = Clean(entry.Requirements),
        Strengths = Clean(entry.Strengths),
        Gaps = Clean(entry.Gaps),
        ApplyEmail = Clean(entry.ApplyEmail),
        Position = Clean(entry.Position),
        Language = entry.Language!,
        Subject = Clean(entry.Subject),
    };

    private static List<string> CleanStack(List<string?>? stack) =>
        (stack ?? []).OfType<string>().Select(s => s.Trim()).Where(s => s.Length > 0).ToList();

    private static bool IsPlainAddress(string email) => MailAddress.TryCreate(email, out var address) && address.Address == email;

    private static string Clean(string? value) => value?.Trim() ?? "";
}
