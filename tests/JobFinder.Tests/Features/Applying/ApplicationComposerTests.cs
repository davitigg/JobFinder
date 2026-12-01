using JobFinder.Domain;
using JobFinder.Features.Applying;

namespace JobFinder.Tests.Features.Applying;

public class ApplicationComposerTests
{
    private static readonly ApplyingOptions Options = new()
    {
        DefaultLanguage = "en",
        Templates = new()
        {
            ["en"] = "CV for the {position} position.\nNino",
            ["ka"] = "რეზიუმე „{position}“ პოზიციისთვის.\nნინო",
        },
    };

    [Fact]
    public void Compose_FillsTheTemplateOfTheAdsLanguage()
    {
        var job = Scored(TestJobs.Assessment(applyEmail: "hr@bank.ge", position: "C# დეველოპერი", language: "ka"));

        var email = ApplicationComposer.Compose(job, Options);

        Assert.Equal(new ComposedEmail("hr@bank.ge", "C# დეველოპერი", "რეზიუმე „C# დეველოპერი“ პოზიციისთვის.\nნინო"), email);
    }

    [Fact]
    public void Compose_UsesTheSubjectTheAdAsksFor()
    {
        var job = Scored(TestJobs.Assessment(applyEmail: "hr@bank.ge", position: "Java Developer", subject: "Java Developer - vacancy 123"));

        var email = ApplicationComposer.Compose(job, Options);

        Assert.Equal(("Java Developer - vacancy 123", "CV for the Java Developer position.\nNino"), (email.Subject, email.Body));
    }

    [Fact]
    public void Compose_FallsBackToTheDefaultLanguageWhenItsTemplateIsGone()
    {
        var job = Scored(TestJobs.Assessment(applyEmail: "hr@bank.ge", position: "Développeur", language: "fr"));

        Assert.StartsWith("CV for the Développeur position.", ApplicationComposer.Compose(job, Options).Body);
    }

    [Fact]
    public async Task LoadProfile_ReadsTheNameAndIgnoresTheRest()
    {
        var path = Path.GetTempFileName();
        await File.WriteAllTextAsync(path, "person:\n  name: Nino Beridze\n  languages:\n    - { language: Georgian, level: native }\nskills:\n  - C#\n");

        var profile = await CandidateProfile.LoadAsync(path, CancellationToken.None);

        Assert.Equal(new CandidateProfile("Nino Beridze"), profile);
        File.Delete(path);
    }

    [Fact]
    public async Task LoadProfile_NamesTheLineOfInvalidYaml()
    {
        var path = Path.GetTempFileName();
        await File.WriteAllTextAsync(path, "person:\n  name: Nino\nhighlights:\n  - \"Quoted\" project name\n");

        var error = await Assert.ThrowsAsync<FormatException>(() => CandidateProfile.LoadAsync(path, CancellationToken.None));

        Assert.Contains("line 4", error.Message);
        File.Delete(path);
    }

    private static Job Scored(Assessment assessment)
    {
        var job = TestJobs.Create();
        job.Assess(assessment);
        return job;
    }
}
