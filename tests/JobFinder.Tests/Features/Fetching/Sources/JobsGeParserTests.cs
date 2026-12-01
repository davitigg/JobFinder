using JobFinder.Features.Fetching.Sources.JobsGe;

namespace JobFinder.Tests.Features.Fetching.Sources;

public class JobsGeParserTests
{
    private static readonly Uri BaseUrl = new("https://jobs.ge/");

    private static string Fixture(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));

    [Fact]
    public void ParseListing_ReadsEveryJobRowWithItsFields()
    {
        var listings = JobsGeParser.ParseListing(
            Fixture("jobsge-listing.html"), new DateOnly(2026, 11, 30), id => new Uri(BaseUrl, $"ge/?view=jobs&id={id}"));

        Assert.Equal(6, listings.Count);
        var first = listings[0];
        Assert.Equal("900101", first.SourceId);
        Assert.Equal("Junior .NET Developer", first.Title);
        Assert.Equal("Example Bank", first.Company);
        Assert.Equal("https://jobs.ge/ge/?view=jobs&id=900101", first.Url);
        Assert.Equal(new DateOnly(2026, 11, 30), first.PublishedOn);
        Assert.Equal(new DateOnly(2026, 12, 30), first.DeadlineOn);
    }

    [Fact]
    public void ParseAd_ReturnsTheFullTextOfAGeorgianAdWithLinkTargets()
    {
        var ad = JobsGeParser.ParseAd(Fixture("jobsge-ad-full-ka.html"), BaseUrl);

        Assert.Contains(".NET დეველოპერის", ad.Text);
        Assert.Contains("https://careers.example.ge/jobs/net-developer", ad.Text);
        Assert.DoesNotContain("<", ad.Text);
        Assert.Null(ad.FullTextUrl);
    }

    [Theory]
    [InlineData("jobsge-ad-stub-ka.html", "https://jobs.ge/en/ads/?view=jobs&id=900202")]
    [InlineData("jobsge-ad-stub-en.html", "https://jobs.ge/ge/ads/?view=jobs&id=900201")]
    public void ParseAd_PointsAStubPageToTheOtherLanguage(string fixture, string fullTextUrl) =>
        Assert.Equal(new Uri(fullTextUrl), JobsGeParser.ParseAd(Fixture(fixture), BaseUrl).FullTextUrl);

    [Fact]
    public void ParseAd_ReturnsTheFullTextOfAnEnglishAd()
    {
        var ad = JobsGeParser.ParseAd(Fixture("jobsge-ad-full-en.html"), BaseUrl);

        Assert.Contains("We are looking for a Backend Developer", ad.Text);
        Assert.Contains("https://careers.example.com/vacancies/backend-developer-2026", ad.Text);
        Assert.Null(ad.FullTextUrl);
    }

    [Fact]
    public void ParseAd_FailsLoudlyWhenThePageLayoutChanges() =>
        Assert.Throws<FormatException>(() => JobsGeParser.ParseAd("<html><body><p>redesigned</p></body></html>", BaseUrl));

    [Theory]
    [InlineData("30 December", 2027, 1, 2, true, 2026, 12, 30)]
    [InlineData("2 January", 2027, 1, 2, true, 2027, 1, 2)]
    [InlineData("5 January", 2026, 12, 30, false, 2027, 1, 5)]
    [InlineData("31 December", 2026, 12, 30, false, 2026, 12, 31)]
    public void ParseDayMonth_InfersTheYear(
        string text, int refYear, int refMonth, int refDay, bool inPast, int year, int month, int day)
    {
        var date = JobsGeParser.ParseDayMonth(text, new DateOnly(refYear, refMonth, refDay), inPast);

        Assert.Equal(new DateOnly(year, month, day), date);
    }

    [Fact]
    public void ParseDayMonth_ReturnsNullForTextThatIsNotADate() =>
        Assert.Null(JobsGeParser.ParseDayMonth("-", new DateOnly(2026, 11, 30), inPast: false));
}
