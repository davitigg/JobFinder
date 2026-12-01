using System.Text;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;

namespace JobFinder.Infrastructure.Html;

public static partial class HtmlText
{
    private static readonly HashSet<string> BlockElements =
    [
        "p", "div", "li", "ul", "ol", "tr", "table", "section", "article",
        "h1", "h2", "h3", "h4", "h5", "h6", "blockquote", "pre",
    ];

    public static string FromHtml(string? html)
    {
        if (string.IsNullOrWhiteSpace(html))
            return "";

        var document = new HtmlParser().ParseDocument(html);
        return ToPlain(document.Body!);
    }

    public static string ToPlain(INode node, bool includeLinkTargets = true)
    {
        var sb = new StringBuilder();
        Walk(node, sb, includeLinkTargets);

        var lines = sb.ToString().Split('\n').Select(line => Whitespace().Replace(line, " ").Trim());
        return BlankLines().Replace(string.Join('\n', lines), "\n\n").Trim();
    }

    private static void Walk(INode node, StringBuilder sb, bool includeLinkTargets)
    {
        switch (node)
        {
            case IText text:
                sb.Append(text.Data.Replace('\n', ' ').Replace('\r', ' '));
                return;

            case IElement { LocalName: "script" or "style" }:
                return;

            case IElement { LocalName: "br" }:
                sb.Append('\n');
                return;

            case IElement element:
                var isBlock = BlockElements.Contains(element.LocalName);
                if (isBlock)
                    sb.Append('\n');
                if (element.LocalName == "li")
                    sb.Append("- ");

                foreach (var child in element.ChildNodes)
                    Walk(child, sb, includeLinkTargets);

                if (element.LocalName == "a" && includeLinkTargets)
                    AppendLinkTarget(element, sb);
                if (isBlock)
                    sb.Append('\n');
                return;

            default:
                foreach (var child in node.ChildNodes)
                    Walk(child, sb, includeLinkTargets);
                return;
        }
    }

    // Apply links and addresses matter for scoring and applying, and the anchor text often hides them.
    private static void AppendLinkTarget(IElement anchor, StringBuilder sb)
    {
        var href = anchor.GetAttribute("href")?.Trim();
        if (string.IsNullOrEmpty(href))
            return;

        var target = href.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase) ? href[7..]
            : href.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? href
            : null;

        if (target is not null && !anchor.TextContent.Contains(target, StringComparison.OrdinalIgnoreCase))
            sb.Append(" (").Append(target).Append(')');
    }

    [GeneratedRegex(@"[ \t ]+")]
    private static partial Regex Whitespace();

    [GeneratedRegex(@"\n{3,}")]
    private static partial Regex BlankLines();
}
