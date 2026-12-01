using JobFinder.Features.Fetching.Sources.LinkedIn;

namespace JobFinder.Tests.Features.Fetching.Sources;

public class LinkedInAlertParserTests
{
    private static readonly IReadOnlyList<LinkedInAlertJob> Jobs =
        LinkedInAlertParser.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "linkedin-alert.html")));

    [Fact]
    public void Parse_ReturnsEachJobOnceInEmailOrder() =>
        Assert.Equal(["4400000001", "4400000002"], Jobs.Select(j => j.JobId));

    [Fact]
    public void Parse_ReadsTitleCompanyAndLocationFromTheCard()
    {
        var job = Jobs[0];

        Assert.Equal("Software Developer (.Net)", job.Title);
        Assert.Equal("Example Communications", job.Company);
        Assert.Equal("Georgia (Hybrid)", job.Location);
    }

    [Fact]
    public void Parse_KeepsOnlyTheCardForTheScorer()
    {
        var text = Jobs[1].Text;

        Assert.Equal("Full Stack Engineer\nSample Recruitment · Georgia (Remote)\n$3,000/month - $4,500/month", text);
        Assert.DoesNotContain("intended for", Jobs[0].Text);
    }

    [Fact]
    public void Parse_FindsNothingInAnEmailWithoutJobLinks() =>
        Assert.Empty(LinkedInAlertParser.Parse("<html><body><p>Your job alert has been created.</p></body></html>"));
}
