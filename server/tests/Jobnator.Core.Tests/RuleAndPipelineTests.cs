using Jobnator.Core.Domain;
using Jobnator.Core.Pipeline;
using Jobnator.Core.Rules;

namespace Jobnator.Core.Tests;

public class RuleAndPipelineTests
{
    private static readonly RuleSubject Subject = new("Analista de Suporte Técnico", "BairesDev LLC", "Brazil", "Help desk role");

    [Theory]
    [InlineData(RuleTarget.Company, RuleMatchType.Contains, "bairesdev", true)]
    [InlineData(RuleTarget.Company, RuleMatchType.Exact, "BairesDev LLC", true)]
    [InlineData(RuleTarget.Company, RuleMatchType.Exact, "BairesDev", false)]
    [InlineData(RuleTarget.Title, RuleMatchType.WholeWord, "suporte", true)]
    [InlineData(RuleTarget.Title, RuleMatchType.WholeWord, "tecnico", true)] // accent-insensitive
    [InlineData(RuleTarget.Title, RuleMatchType.WholeWord, "port", false)]
    [InlineData(RuleTarget.Title, RuleMatchType.Regex, "^analista", true)]
    [InlineData(RuleTarget.Description, RuleMatchType.Regex, "[invalid", false)]
    public void Matches_rules(RuleTarget target, RuleMatchType type, string value, bool expected) =>
        Assert.Equal(expected, RuleEngine.Matches(new FilterRule { Target = target, MatchType = type, Value = value, Enabled = true }, Subject));

    [Fact]
    public void Allow_wins_over_drop()
    {
        FilterRule[] rules =
        [
            new() { Id = 1, Target = RuleTarget.Title, MatchType = RuleMatchType.WholeWord, Value = "suporte", Action = RuleAction.Drop },
            new() { Id = 2, Target = RuleTarget.Company, MatchType = RuleMatchType.Contains, Value = "baires", Action = RuleAction.Allow },
        ];
        var outcome = RuleEngine.Evaluate(Subject, rules, profileId: null);
        Assert.Equal(RuleAction.Allow, outcome.Action);
        Assert.Equal(2, outcome.Rule!.Id);
    }

    [Fact]
    public void Ignores_rules_of_other_profiles()
    {
        FilterRule[] rules = [new() { Id = 1, ProfileId = 99, Target = RuleTarget.Title, MatchType = RuleMatchType.Contains, Value = "suporte", Action = RuleAction.Drop }];
        Assert.Null(RuleEngine.Evaluate(Subject, rules, profileId: 1).Action);
    }

    private static readonly SearchProfile Profile = new()
    {
        Id = 1, WorkplaceTypes = [WorkplaceType.Remote], TitleMustContain = [".net", "c#"], MaxApplicants = 200,
    };

    private static RawJob Raw(string title = "Desenvolvedor .NET", string applicants = "50 applicants", string location = "Brazil (Remote)") => new()
    {
        Source = JobSource.LinkedIn, ExternalId = "1", Url = "https://linkedin.com/jobs/view/1", Title = title, Company = "Acme", Location = location,
        ApplicantsText = applicants, PostedText = "1 hour ago",
        Description = "Estamos em busca de uma pessoa desenvolvedora para atuar com C# e .NET. Você vai trabalhar com o nosso time no desenvolvimento de APIs. Requisitos: experiência com SQL e conhecimento em Azure.",
    };

    [Fact]
    public void Accepts_matching_job()
    {
        var r = JobPipeline.Process(Raw(), Profile, new AppSettings { HighlightKeywords = ["C#", "SQL"] }, [], DateTimeOffset.UtcNow);
        Assert.True(r.Accepted);
        Assert.Equal(JobLanguage.Pt, r.Job!.Language);
        Assert.Equal(WorkplaceType.Remote, r.Job.WorkplaceType);
        Assert.Equal(50, r.Job.ApplicantCount);
        Assert.True(r.Job.MatchScore > 0);
    }

    [Theory]
    [InlineData("Java Developer", "50 applicants", "Brazil (Remote)", FilterReasons.Title)]
    [InlineData("Dev .NET", "Over 200 applicants", "Brazil (Remote)", FilterReasons.Applicants)]
    [InlineData("Dev .NET", "50 applicants", "São Paulo (On-site)", FilterReasons.Workplace)]
    public void Drops_with_reason(string title, string applicants, string location, string reason)
    {
        var r = JobPipeline.Process(Raw(title, applicants, location), Profile, new AppSettings(), [], DateTimeOffset.UtcNow);
        Assert.False(r.Accepted);
        Assert.Equal(reason, r.DroppedReason);
    }

    [Fact]
    public void Board_workplace_wins_over_text()
    {
        var raw = Raw(location: "São Paulo (On-site)") with { Source = JobSource.Gupy, KnownWorkplace = WorkplaceType.Remote };
        var r = JobPipeline.Process(raw, Profile, new AppSettings(), [], DateTimeOffset.UtcNow);
        Assert.Equal(WorkplaceType.Remote, r.Job!.WorkplaceType);
    }

    [Theory]
    [InlineData("Brazil", new[] { "United States" }, false)]
    [InlineData("Brazil", new[] { "Brazil", "Argentina" }, true)]
    [InlineData("Italy", new[] { "Europe" }, true)]
    [InlineData("Italy", new[] { "Worldwide" }, true)]
    public void Location_restrictions(string profileLocation, string[] restrictions, bool allowed) =>
        Assert.Equal(allowed, JobPipeline.LocationAllowed(restrictions, profileLocation));

    [Fact]
    public void Hide_rule_stores_job_as_hidden()
    {
        FilterRule[] rules = [new() { Id = 7, Target = RuleTarget.Company, MatchType = RuleMatchType.Exact, Value = "acme", Action = RuleAction.Hide }];
        var r = JobPipeline.Process(Raw(), Profile, new AppSettings(), rules, DateTimeOffset.UtcNow);
        Assert.Equal(JobStatus.Hidden, r.Job!.Status);
        Assert.Equal(7, r.Job.HiddenByRuleId);
    }
}
