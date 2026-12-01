using JobFinder.Features.Fetching.LinkedPages;

namespace JobFinder.Tests.Features.Fetching.LinkedPages;

public class PageTextExtractorTests
{
    private static string Fixture(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));

    [Fact]
    public void Extract_ReadsAServerRenderedHiringPageWrappedInAForm()
    {
        var page = PageTextExtractor.Extract(Fixture("linked-form.html"));

        Assert.True(page.HasContent);
        Assert.Contains("ძირითადი მოთხოვნები", page.Text);
        Assert.DoesNotContain("რეზიუმეს გაგზავნა", page.Text);
        Assert.DoesNotContain("<", page.Text);
    }

    [Fact]
    public void Extract_PrefersTheJobPostingDataOfAJavaScriptApp()
    {
        var page = PageTextExtractor.Extract(Fixture("linked-jsonld.html"));

        Assert.True(page.HasContent);
        Assert.StartsWith("Senior Backend Engineer at Example Labs", page.Text);
        Assert.True(page.Text.Length > 500, $"Expected the full description, got {page.Text.Length} chars");
    }

    [Fact]
    public void Extract_FlagsAJavaScriptShellAndKeepsItsMetadataAsFallback()
    {
        var page = PageTextExtractor.Extract(Fixture("linked-shell.html"));

        Assert.False(page.HasContent);
        Assert.Contains("Example Co - Data Analyst", page.Text);
    }
}
