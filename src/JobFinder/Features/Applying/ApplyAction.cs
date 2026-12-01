using System.Globalization;

namespace JobFinder.Features.Applying;

// What a button asks the listener to do, carried in the button's callback data as "verb:id".
public sealed record ApplyAction(string Verb, long Id)
{
    // Job ids.
    public const string Apply = "apply";
    public const string ToggleApplied = "applied";
    public const string Back = "back";

    // Application ids.
    public const string Send = "send";
    public const string Cancel = "cancel";

    public string Data => $"{Verb}:{Id.ToString(CultureInfo.InvariantCulture)}";

    public static ApplyAction? Parse(string? data) =>
        data?.Split(':') is [var verb, var id] && long.TryParse(id, CultureInfo.InvariantCulture, out var value)
            ? new ApplyAction(verb, value)
            : null;
}
