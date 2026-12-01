using JobFinder.Domain;
using JobFinder.Features.Bot;

namespace JobFinder.Tests.Features.Bot;

public class ApplyViewsTests
{
    [Fact]
    public void Draft_ShowsTheEmailUnderTheCardTitleWithSendAndCancel()
    {
        var job = TestJobs.Create();
        job.Assess(TestJobs.Assessment(applyEmail: "hr@bank.ge"));
        var draft = JobApplication.Draft(job.Id, "hr@bank.ge", "Developer", "Body & text", TestJobs.Now);

        var view = ApplyViews.Draft(draft, job, "CV.pdf");

        Assert.Equal(
            "🟢 <b>80</b> · <a href=\"https://example.ge/1\"><b>.NET Developer</b></a>\n\nTo: hr@bank.ge\nSubject: Developer\nAttached: CV.pdf\n\nBody &amp; text",
            view.Html);
        Assert.Equal(["Send", "Cancel"], Assert.Single(view.Keyboard!.Rows).Select(button => button.Text));
    }
}
