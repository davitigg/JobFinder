using JobFinder.Features.Alerts;

namespace JobFinder.Tests.Features.Alerts;

public class JobCardTests
{
    [Fact]
    public void Format_LaysOutOneFactPerLineAndEscapesAdText()
    {
        var job = TestJobs.Create(source: "jobs.ge", title: ".NET & C# Developer", deadline: TestJobs.Today.AddDays(5));
        var assessment = TestJobs.Assessment(salary: "3,000–4,000 ₾ net", requirements: "5+ years <C#>");

        var message = JobCard.Format(job, assessment);

        Assert.Equal(
            """
            🟢 <b>80</b> · <a href="https://example.ge/1"><b>.NET &amp; C# Developer</b></a>
            Hash Bank (Banking)
            On-site, Tbilisi
            3,000–4,000 ₾ net
            .NET · SQL Server
            Until 5 Dec

            <blockquote expandable><b>Requirements</b>
            5+ years &lt;C#&gt;

            <b>Gaps</b>
            Redis</blockquote>
            """.ReplaceLineEndings("\n"),
            message.Html);
    }

    [Fact]
    public void Format_SendsYouToTheSiteWhenTheAdHasNoEmail()
    {
        var card = JobCard.Format(TestJobs.Create(source: "LinkedIn"), TestJobs.Assessment());

        var (apply, applied) = (card.Keyboard!.Rows[0][0], card.Keyboard.Rows[0][1]);
        Assert.Equal(("Apply on LinkedIn", "https://example.ge/1"), (apply.Text, apply.Url));
        Assert.Equal(("☐ Applied", "applied:0"), (applied.Text, applied.CallbackData));
    }

    [Fact]
    public void Format_DraftsAnEmailWhenTheAdGivesOneAndShowsWhenYouApplied()
    {
        var card = JobCard.Format(TestJobs.Create(), TestJobs.Assessment(applyEmail: "hr@bank.ge"), appliedOn: TestJobs.Today);

        var (apply, applied) = (card.Keyboard!.Rows[0][0], card.Keyboard.Rows[0][1]);
        Assert.Equal(("Apply by email", "apply:0"), (apply.Text, apply.CallbackData));
        Assert.Equal("☑ Applied 30 Nov", applied.Text);
    }

    [Fact]
    public void Format_PrefersTheTitleAndSkipsMissingLines()
    {
        var job = TestJobs.Create(title: "უფროსი დეველოპერი", company: null);
        var assessment = TestJobs.Assessment(title: "Senior Developer", workplace: "", stack: [], requirements: "", gaps: "");

        var html = JobCard.Format(job, assessment).Html;

        Assert.Equal("🟢 <b>80</b> · <a href=\"https://example.ge/1\"><b>Senior Developer</b></a>\nBanking", html);
    }
}
