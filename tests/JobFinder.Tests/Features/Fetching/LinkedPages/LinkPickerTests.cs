using JobFinder.Features.Fetching.LinkedPages;

namespace JobFinder.Tests.Features.Fetching.LinkedPages;

public class LinkPickerTests
{
    private static readonly LinkedPagesOptions Options = new()
    {
        ShortAdChars = 1500,
        MaxLinksPerAd = 2,
        SkippedHosts = ["jobs.ge", "hr.ge", "facebook.com"],
    };

    private readonly LinkPicker _picker = new(Microsoft.Extensions.Options.Options.Create(Options));

    [Fact]
    public void Pick_KeepsJobPagesAndSkipsSocialHomePagesFilesAndDuplicates()
    {
        var ad = """
            Apply here: https://hel-ai.com/apply/t4jGH. Our site: https://crocobet.com/ and (https://www.facebook.com/company/jobs)
            Details https://jobs.ge/ge/?view=jobs&id=1 or https://cdn.example.ge/vacancy.pdf
            Again https://hel-ai.com/apply/t4jGH then https://careers.example.com/jobs/42?src=jobs.ge and https://third.example.com/x
            """;

        Assert.Equal(
            ["https://hel-ai.com/apply/t4jGH", "https://careers.example.com/jobs/42?src=jobs.ge"],
            _picker.Pick(ad));
    }

    [Fact]
    public void Pick_LeavesLongAdsAlone() =>
        Assert.Empty(_picker.Pick(new string('x', Options.ShortAdChars) + " https://careers.example.com/jobs/42"));
}
