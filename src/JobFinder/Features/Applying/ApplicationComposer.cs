using JobFinder.Domain;

namespace JobFinder.Features.Applying;

public sealed record ComposedEmail(string To, string Subject, string Body);

public static class ApplicationComposer
{
    // A template removed after the job was scored falls back to the default language.
    public static ComposedEmail Compose(Job job, ApplyingOptions options)
    {
        var assessment = job.Assessment ?? throw new InvalidOperationException($"Job {job.Id} is not scored.");
        if (assessment.ApplyEmail.Length == 0)
            throw new InvalidOperationException($"Job {job.Id} has no application email.");

        var template = options.Templates.GetValueOrDefault(assessment.Language) ?? options.Templates[options.DefaultLanguage];
        var subject = assessment.Subject.Length > 0 ? assessment.Subject : assessment.Position;

        return new ComposedEmail(assessment.ApplyEmail, subject, template.Replace("{position}", assessment.Position));
    }
}
