using Microsoft.Playwright;

namespace Backend.Scraper;

public record ParsedJob(
    string Title,
    string CompanyName,
    string Location,
    string TimePosted,
    string ApplicantsCount,
    string Description,
    string TopText,
    string JsonLd,
    string EmpType,
    bool EasyApply
);

public static class LinkedInDomParser
{
    public static async Task<ParsedJob> ParseJobPageAsync(IPage detailPage)
    {
        var titleEl = await detailPage.QuerySelectorAsync(".top-card-layout__title");
        var companyEl = await detailPage.QuerySelectorAsync(".topcard__org-name-link");
        var locationEl = await detailPage.QuerySelectorAsync(".topcard__flavor--bullet");
        var timeEl = await detailPage.QuerySelectorAsync(".posted-time-ago__text");
        var applicantsEl = await detailPage.QuerySelectorAsync(".num-applicants__caption");
        var descEl = await detailPage.QuerySelectorAsync(".description__text");
        var topCardEl = await detailPage.QuerySelectorAsync(".top-card-layout");
        
        string topText = topCardEl != null ? await topCardEl.InnerTextAsync() : "";
        string titulo = titleEl != null ? (await titleEl.InnerTextAsync()).Trim() : "";
        string companyName = companyEl != null ? (await companyEl.InnerTextAsync()).Trim() : "Sem Empresa";
        string location = locationEl != null ? (await locationEl.InnerTextAsync()).Trim() : "Sem Local";
        string timePosted = timeEl != null ? (await timeEl.InnerTextAsync()).Trim() : "";
        string applicantsCount = applicantsEl != null ? (await applicantsEl.InnerTextAsync()).Trim() : "";
        string desc = descEl != null ? (await descEl.InnerTextAsync()).Trim() : "";

        var isEasyApplyBtn = await detailPage.QuerySelectorAsync("[data-tracking-control-name='public_jobs_apply-link-onsite']");
        bool easyApply = (isEasyApplyBtn != null);

        var criteria = await detailPage.QuerySelectorAllAsync(".description__job-criteria-item");
        string empType = "";
        if (criteria.Count >= 2)
        {
            empType = await criteria[1].InnerTextAsync();
            empType = empType.Replace("Tipo de emprego", "").Replace("Employment type", "").Trim();
        }

        var jsonLdEl = await detailPage.QuerySelectorAsync("script[type='application/ld+json']");
        string jsonLd = jsonLdEl != null ? await jsonLdEl.InnerTextAsync() : "";

        return new ParsedJob(
            titulo,
            companyName,
            location,
            timePosted,
            applicantsCount,
            desc,
            topText,
            jsonLd,
            empType,
            easyApply
        );
    }
}
