using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;

namespace Jobnator.Infrastructure.Sources;

public static partial class HtmlText
{
    private static readonly HtmlParser Parser = new();

    /// <summary>Plain text from an HTML fragment, keeping line breaks for &lt;br&gt;, paragraphs and list items.</summary>
    public static string ToPlainText(string? html)
    {
        if (string.IsNullOrWhiteSpace(html)) return "";
        var doc = Parser.ParseDocument($"<body>{html}</body>");
        return ToPlainText(doc.Body!);
    }

    public static string ToPlainText(IElement root)
    {
        var sb = new StringBuilder();
        Walk(root);
        var text = WebUtility.HtmlDecode(sb.ToString()).Replace(' ', ' ');
        text = Regex.Replace(text, @"[ \t]+", " ");
        text = Regex.Replace(text, @" *\n *", "\n");
        return Regex.Replace(text, @"\n{3,}", "\n\n").Trim();

        void Walk(INode node)
        {
            foreach (var child in node.ChildNodes)
            {
                switch (child)
                {
                    case IText t:
                        sb.Append(t.Data.Replace('\n', ' '));
                        break;
                    case IElement el when el.LocalName == "br":
                        sb.Append('\n');
                        break;
                    case IElement el when el.LocalName is "script" or "style":
                        break;
                    case IElement el:
                        var block = el.LocalName is "p" or "div" or "ul" or "ol" or "h1" or "h2" or "h3" or "h4" or "h5" or "section";
                        if (el.LocalName == "li") sb.Append("\n• ");
                        else if (block) sb.Append('\n');
                        Walk(el);
                        if (block) sb.Append('\n');
                        break;
                }
            }
        }
    }

    /// <summary>Single-line text: tags removed, whitespace collapsed.</summary>
    public static string Inline(string? html) =>
        string.IsNullOrEmpty(html) ? "" : Whitespace().Replace(WebUtility.HtmlDecode(Tags().Replace(html, "")), " ").Trim();

    [GeneratedRegex(@"<[^>]+>")]
    private static partial Regex Tags();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
