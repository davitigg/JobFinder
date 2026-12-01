using System.Globalization;
using System.Text;
using JobFinder.Domain;
using JobFinder.Features.Applying;
using JobFinder.Infrastructure;
using JobFinder.Infrastructure.Telegram;

namespace JobFinder.Features.Alerts;

// One Telegram message per job. One kind of fact per line, so no labels are needed, with the details in a
// collapsed quote. The title links to the ad, which also shows where it was posted.
public static class JobCard
{
    public static DateOnly? AppliedOn(DateTime? appliedAtUtc, TimeProvider time) =>
        appliedAtUtc is { } utc ? DateOnly.FromDateTime(time.ToLocal(utc)) : null;

    public static TelegramMessage Format(Job job, Assessment assessment, DateOnly? appliedOn = null)
    {
        var lines = new List<string> { TitleLine(job, assessment) };

        AddIfPresent(lines, Employer(job.Company, assessment.Domain));
        AddIfPresent(lines, assessment.Workplace);
        AddIfPresent(lines, assessment.Salary);
        AddIfPresent(lines, string.Join(" · ", assessment.Stack));
        // A date rather than "2 days left": a sent message never updates itself, so a countdown would go stale.
        if (job.DeadlineOn is { } deadline)
            lines.Add("Until " + deadline.ToString("d MMM", CultureInfo.InvariantCulture));

        var details = new[] { ("Requirements", assessment.Requirements), ("Strengths", assessment.Strengths), ("Gaps", assessment.Gaps) }
            .Where(section => !string.IsNullOrWhiteSpace(section.Item2))
            .Select(section => $"<b>{section.Item1}</b>\n{TelegramHtml.Escape(section.Item2)}")
            .ToList();

        var html = new StringBuilder(string.Join("\n", lines));
        if (details.Count > 0)
            html.Append($"\n\n<blockquote expandable>{string.Join("\n\n", details)}</blockquote>");

        return new TelegramMessage(html.ToString(), Buttons(job, assessment, appliedOn));
    }

    public static string TitleLine(Job job, Assessment assessment)
    {
        var title = string.IsNullOrWhiteSpace(assessment.Title) ? job.Title : assessment.Title;
        return $"{ScoreDot(assessment.Score)} <b>{assessment.Score}</b> · <a href=\"{TelegramHtml.Escape(job.Url)}\"><b>{TelegramHtml.Escape(title.Trim())}</b></a>";
    }

    // Every card has the same two buttons: how you apply, and whether you did. An email is drafted and sent
    // from here; without one you apply on the site. Sending ticks the checkbox, and you tick it after a site.
    private static InlineKeyboard Buttons(Job job, Assessment assessment, DateOnly? appliedOn)
    {
        var apply = assessment.ApplyEmail.Length == 0
            ? InlineButton.Link($"Apply on {job.Source}", job.Url)
            : InlineButton.Action("Apply by email", new ApplyAction(ApplyAction.Apply, job.Id).Data);
        var applied = InlineButton.Action(
            appliedOn is { } on ? "☑ Applied " + on.ToString("d MMM", CultureInfo.InvariantCulture) : "☐ Applied",
            new ApplyAction(ApplyAction.ToggleApplied, job.Id).Data);

        return new InlineKeyboard([[apply, applied]]);
    }

    public static string ScoreDot(int score) => score switch
    {
        >= 80 => "🟢",
        >= 65 => "🟡",
        _ => "🟠",
    };

    private static string Employer(string? company, string domain) => (company?.Trim(), domain.Trim()) switch
    {
        ({ Length: > 0 } c, { Length: > 0 } d) => $"{c} ({d})",
        ({ Length: > 0 } c, _) => c,
        (_, var d) => d,
    };

    private static void AddIfPresent(List<string> lines, string? text)
    {
        if (!string.IsNullOrWhiteSpace(text))
            lines.Add(TelegramHtml.Escape(text.Trim()));
    }
}
