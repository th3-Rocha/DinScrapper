using System.Text;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using Jobnator.Core.Pipeline;
using Jobnator.Core.Text;

namespace Jobnator.Infrastructure.Scraping;

public sealed record SearchCard(long LinkedInId, string Url, string Title, string Company, string Location, DateOnly? ListedDate);

/// <summary>
/// Parses LinkedIn's public "guest" job HTML. All selectors live here, so a layout change
/// on LinkedIn's side only needs fixing in one file (and the fixtures in the tests).
/// Labels are matched in English, Portuguese and Italian.
/// </summary>
public static partial class LinkedInHtmlParser
{
    private static readonly HtmlParser Parser = new();

    private static readonly string[] EmploymentTypeLabels = ["employment type", "tipo de emprego", "tipo di impiego"];
    private static readonly string[] SeniorityLabels = ["seniority level", "nivel de experiencia", "livello di anzianita"];
    private static readonly string[] EasyApplyTexts = ["easy apply", "candidatura simplificada", "candidatura semplice"];

    public static IReadOnlyList<SearchCard> ParseSearchResults(string html)
    {
        var doc = Parser.ParseDocument(html);
        var cards = new List<SearchCard>();

        foreach (var card in doc.QuerySelectorAll("[data-entity-urn^='urn:li:jobPosting:']"))
        {
            var urn = card.GetAttribute("data-entity-urn")!;
            if (!long.TryParse(urn[(urn.LastIndexOf(':') + 1)..], out var id)) continue;

            var href = card.QuerySelector("a.base-card__full-link")?.GetAttribute("href") ?? "";
            DateOnly? listed = DateOnly.TryParse(card.QuerySelector("time")?.GetAttribute("datetime"), out var d) ? d : null;

            cards.Add(new SearchCard(
                id,
                CleanUrl(href, id),
                Text(card.QuerySelector(".base-search-card__title")),
                Text(card.QuerySelector(".base-search-card__subtitle")),
                Text(card.QuerySelector(".job-search-card__location")),
                listed));
        }

        return cards;
    }

    /// <summary>Returns null when the page doesn't look like a job posting (layout change, block page…).</summary>
    public static RawJob? ParseJobPosting(string html, SearchCard card)
    {
        var doc = Parser.ParseDocument(html);
        var title = Text(doc.QuerySelector(".top-card-layout__title, .topcard__title"));
        var descriptionEl = doc.QuerySelector(".show-more-less-html__markup, .description__text");
        if (title.Length == 0 && descriptionEl is null) return null;

        var criteria = doc.QuerySelectorAll(".description__job-criteria-item")
            .Select(li => (
                Label: TextNormalizer.Normalize(Text(li.QuerySelector(".description__job-criteria-subheader"))),
                Value: Text(li.QuerySelector(".description__job-criteria-text"))))
            .ToList();

        var location = doc.QuerySelectorAll("span.topcard__flavor--bullet").Select(Text).FirstOrDefault(t => t.Length > 0) ?? "";

        var applyTexts = doc.QuerySelectorAll("button, a")
            .Where(e => (e.GetAttribute("data-tracking-control-name") ?? "").Contains("apply", StringComparison.Ordinal))
            .ToList();
        var easyApply =
            doc.QuerySelector("[data-tracking-control-name='public_jobs_apply-link-onsite']") is not null ||
            applyTexts.Any(e => EasyApplyTexts.Any(t => TextNormalizer.Normalize(e.TextContent).Contains(t)));

        return new RawJob
        {
            LinkedInId = card.LinkedInId,
            Url = card.Url,
            Title = title.Length > 0 ? title : card.Title,
            Company = FirstNonEmpty(Text(doc.QuerySelector(".topcard__org-name-link")), Text(doc.QuerySelector(".topcard__flavor")), card.Company),
            Location = FirstNonEmpty(location, card.Location),
            PostedText = Text(doc.QuerySelector(".posted-time-ago__text")),
            ListedDate = card.ListedDate,
            ApplicantsText = FirstNonEmpty(Text(doc.QuerySelector(".num-applicants__caption")), Text(doc.QuerySelector(".num-applicants__figure"))),
            Description = descriptionEl is null ? "" : BlockText(descriptionEl),
            EmploymentType = criteria.FirstOrDefault(c => EmploymentTypeLabels.Contains(c.Label)).Value ?? "",
            Seniority = criteria.FirstOrDefault(c => SeniorityLabels.Contains(c.Label)).Value ?? "",
            IsEasyApply = easyApply,
        };
    }

    /// <summary>Canonical job URL without tracking parameters.</summary>
    public static string CleanUrl(string href, long id)
    {
        var url = href.Split('?')[0];
        return url.StartsWith("http", StringComparison.Ordinal) ? url : $"https://www.linkedin.com/jobs/view/{id}";
    }

    private static string Text(IElement? e) => e is null ? "" : Whitespace().Replace(e.TextContent, " ").Trim();

    private static string FirstNonEmpty(params string[] values) => values.FirstOrDefault(v => v.Length > 0) ?? "";

    /// <summary>Text with line breaks preserved for &lt;br&gt;, paragraphs and list items.</summary>
    private static string BlockText(IElement root)
    {
        var sb = new StringBuilder();
        Walk(root);
        var text = Regex.Replace(sb.ToString(), @"[ \t]+", " ");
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
                    case IElement el:
                        var block = el.LocalName is "p" or "div" or "ul" or "ol" or "h1" or "h2" or "h3" or "h4";
                        if (el.LocalName == "li") sb.Append("\n• ");
                        else if (block) sb.Append('\n');
                        Walk(el);
                        if (block) sb.Append('\n');
                        break;
                }
            }
        }
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
