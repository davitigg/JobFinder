using JobFinder.Infrastructure.Html;

namespace JobFinder.Tests.Infrastructure.Html;

public class HtmlTextTests
{
    [Fact]
    public void FromHtml_KeepsLineStructureAndDropsMarkup()
    {
        var text = HtmlText.FromHtml("<div><b>Role</b>:  Backend\ndeveloper<br/>Tbilisi</div><ul><li>C#</li><li>SQL</li></ul><script>x()</script>");

        Assert.Equal("Role: Backend developer\nTbilisi\n\n- C#\n\n- SQL", text);
    }

    [Fact]
    public void FromHtml_AppendsHiddenLinkTargetsOnce()
    {
        var text = HtmlText.FromHtml(
            """<p><a href="https://apply.example/1">Apply here</a> or <a href="mailto:hr@example.ge">email us</a> or <a href="https://x.ge">https://x.ge</a></p>""");

        Assert.Equal("Apply here (https://apply.example/1) or email us (hr@example.ge) or https://x.ge", text);
    }
}
