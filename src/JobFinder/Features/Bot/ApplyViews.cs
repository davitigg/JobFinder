using System.Text;
using JobFinder.Domain;
using JobFinder.Features.Alerts;
using JobFinder.Features.Applying;
using JobFinder.Infrastructure.Telegram;

namespace JobFinder.Features.Bot;

// What a job card turns into after "Apply by email": the email exactly as it will be sent.
// When a send fails or is cut off, the same view explains it and leads back to the card.
public static class ApplyViews
{
    public static TelegramMessage Draft(JobApplication application, Job job, string cvFileName)
    {
        var html = new StringBuilder()
            .Append(JobCard.TitleLine(job, job.Assessment!)).Append("\n\n")
            .Append($"To: {TelegramHtml.Escape(application.To)}\n")
            .Append($"Subject: {TelegramHtml.Escape(application.Subject)}\n")
            .Append($"Attached: {TelegramHtml.Escape(cvFileName)}\n\n")
            .Append(TelegramHtml.Escape(application.Body));

        if (Status(application) is { } status)
            html.Append("\n\n").Append(status);

        var keyboard = application.Status == ApplicationStatus.Draft
            ? new InlineKeyboard([[
                InlineButton.Action("Send", new ApplyAction(ApplyAction.Send, application.Id).Data),
                InlineButton.Action("Cancel", new ApplyAction(ApplyAction.Cancel, application.Id).Data)]])
            : new InlineKeyboard([[InlineButton.Action("Back", new ApplyAction(ApplyAction.Back, application.JobId).Data)]]);

        return new TelegramMessage(html.ToString(), keyboard);
    }

    private static string? Status(JobApplication application) => application.Status switch
    {
        ApplicationStatus.Sending => "<b>Sending was cut off.</b> It may or may not have gone out: check your Sent folder before applying again.",
        ApplicationStatus.Failed => $"<b>Not sent.</b> {TelegramHtml.Escape(application.Error ?? "")}",
        _ => null,
    };
}
