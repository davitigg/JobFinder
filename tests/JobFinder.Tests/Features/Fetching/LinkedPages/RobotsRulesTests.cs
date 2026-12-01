using JobFinder.Features.Fetching.LinkedPages;

namespace JobFinder.Tests.Features.Fetching.LinkedPages;

public class RobotsRulesTests
{
    [Fact]
    public void Parse_TakesDisallowRulesFromTheStarGroupOnly()
    {
        var rules = RobotsRules.Parse("""
            User-agent: GPTBot
            Disallow: /

            User-agent: *
            Allow: /
            # Block typical private areas
            Disallow: /api/
            Disallow: /_next/ # build output
            Disallow:
            """);

        Assert.Equal(["/api/", "/_next/"], rules);
    }

    [Fact]
    public void Parse_AppliesRulesSharedByAGroupThatListsSeveralAgents() =>
        Assert.Equal(["/admin/"], RobotsRules.Parse("User-agent: Googlebot\nUser-agent: *\nDisallow: /admin/\n"));
}
