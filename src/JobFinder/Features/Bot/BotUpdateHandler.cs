using System.Globalization;
using JobFinder.Domain;
using JobFinder.Features.Alerts;
using JobFinder.Features.Applying;
using JobFinder.Infrastructure.Persistence;
using JobFinder.Infrastructure.Persistence.Queries;
using JobFinder.Infrastructure.Telegram;
using Microsoft.Extensions.Logging;

namespace JobFinder.Features.Bot;

// A job's card is one message that changes in place: "Apply by email" turns it into the draft,
// and Send, Cancel or Back turn it back into the card. The Applied checkbox toggles on the card itself.
public sealed class BotUpdateHandler(
    TelegramApi telegram,
    ApplicationService applications,
    JobFinderDbContext db,
    TimeProvider time,
    ILogger<BotUpdateHandler> logger)
{
    private const string Help = "/threshold shows the match threshold\n/threshold 60 changes it";
    private const string OutOfDate = "This card is out of date.";

    public async Task HandleAsync(TelegramUpdate update, CancellationToken ct)
    {
        if (update.CallbackQuery is { Message: { } source } press && telegram.IsOwnChat(source.Chat.Id))
            await AnswerPressAsync(press, source.MessageId, ct);
        else if (update.Message is { } message && telegram.IsOwnChat(message.Chat.Id))
            await telegram.SendAsync(new TelegramMessage(TelegramHtml.Escape(await ReplyAsync(message.Text, ct))), ct);
    }

    // Every press gets an answer: without one the button keeps spinning and a failure goes unnoticed.
    private async Task AnswerPressAsync(ButtonPress press, long messageId, CancellationToken ct)
    {
        try
        {
            await telegram.AnswerButtonAsync(press.Id, await PressAsync(ApplyAction.Parse(press.Data), messageId, ct), ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not TelegramException)
        {
            logger.LogError(ex, "Button {Data} failed", press.Data);
            await telegram.AnswerButtonAsync(press.Id, $"That didn't work: {ex.Message}", ct, alert: true);
        }
    }

    // Returns the short note Telegram shows after the press, or null when the message itself shows the result.
    private Task<string?> PressAsync(ApplyAction? action, long messageId, CancellationToken ct) => action?.Verb switch
    {
        ApplyAction.Apply => ApplyAsync(action.Id, messageId, ct),
        ApplyAction.ToggleApplied => ToggleAppliedAsync(action.Id, messageId, ct),
        ApplyAction.Back => BackAsync(action.Id, messageId, ct),
        ApplyAction.Send => SendAsync(action.Id, messageId, ct),
        ApplyAction.Cancel => CancelAsync(action.Id, messageId, ct),
        _ => Task.FromResult<string?>(OutOfDate),
    };

    private async Task<string?> ApplyAsync(long jobId, long messageId, CancellationToken ct)
    {
        if (await FindCardJobAsync(jobId, messageId, ct) is not { } job)
            return OutOfDate;
        if (job.Assessment!.ApplyEmail.Length == 0)
            return $"This ad has no email; apply on {job.Source}.";
        if (!File.Exists(applications.CvPath))
            return $"CV not found: {applications.CvPath}";

        var application = await applications.DraftAsync(job, ct);
        await ShowDraftAsync(application, job, messageId, ct);
        return null;
    }

    private async Task<string?> ToggleAppliedAsync(long jobId, long messageId, CancellationToken ct)
    {
        if (await FindCardJobAsync(jobId, messageId, ct) is not { } job)
            return OutOfDate;

        await applications.ToggleAppliedAsync(job, ct);
        await ShowCardAsync(job, messageId, ct);
        return null;
    }

    private async Task<string?> BackAsync(long jobId, long messageId, CancellationToken ct)
    {
        if (await FindCardJobAsync(jobId, messageId, ct) is not { } job)
            return OutOfDate;

        await ShowCardAsync(job, messageId, ct);
        return null;
    }

    private async Task<string?> SendAsync(long applicationId, long messageId, CancellationToken ct)
    {
        var application = await db.Applications.FindAsync([applicationId], ct);
        if (application is null || await FindCardJobAsync(application.JobId, messageId, ct) is not { } job)
            return OutOfDate;
        if (!File.Exists(applications.CvPath))
            return $"CV not found: {applications.CvPath}";

        var outcome = await applications.SendAsync(application.Id, ct);

        // Sent, or a draft a double press already dealt with: show the card. A failed or cut-off send stays on the draft view to explain.
        if (application.Status is ApplicationStatus.Sent or ApplicationStatus.Cancelled)
            await ShowCardAsync(job, messageId, ct);
        else
            await ShowDraftAsync(application, job, messageId, ct);

        return outcome switch
        {
            SendOutcome.Sent => "Sent",
            SendOutcome.Failed => "Not sent",
            SendOutcome.Unknown => "Sending was cut off",
            _ => null,
        };
    }

    private async Task<string?> CancelAsync(long applicationId, long messageId, CancellationToken ct)
    {
        var application = await db.Applications.FindAsync([applicationId], ct);
        if (application is null || await FindCardJobAsync(application.JobId, messageId, ct) is not { } job)
            return OutOfDate;

        await applications.CancelAsync(application.Id, ct);
        await ShowCardAsync(job, messageId, ct);
        return null;
    }

    // Buttons work only on the job's latest card. Older cards stay in the chat, and after a relisting or a
    // fresh database the ids in their buttons can belong to another job or draft.
    private async Task<Job?> FindCardJobAsync(long jobId, long messageId, CancellationToken ct) =>
        await db.Jobs.FindAsync([jobId], ct) is { Assessment: not null } job && job.CardMessageId == messageId ? job : null;

    private async Task<string> ReplyAsync(string? text, CancellationToken ct)
    {
        var words = (text ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        switch (words)
        {
            case ["/threshold"]:
                return $"Threshold: {await db.GetThresholdAsync(ct)}";
            case ["/threshold", var value] when int.TryParse(value, CultureInfo.InvariantCulture, out var threshold) && threshold is >= 0 and <= 100:
                await db.SetThresholdAsync(threshold, ct);
                return $"Threshold set to {threshold}. Jobs scoring {threshold} or more are sent from the next run.";
            case ["/threshold", ..]:
                return "Use /threshold, or /threshold with a number from 0 to 100.";
            default:
                return Help;
        }
    }

    private Task ShowDraftAsync(JobApplication application, Job job, long messageId, CancellationToken ct) =>
        telegram.EditAsync(messageId, ApplyViews.Draft(application, job, Path.GetFileName(applications.CvPath)), ct);

    private Task ShowCardAsync(Job job, long messageId, CancellationToken ct) =>
        telegram.EditAsync(messageId, JobCard.Format(job, job.Assessment!, JobCard.AppliedOn(job.AppliedAt, time)), ct);
}
