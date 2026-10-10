using Jobnator.Core.Classification;
using Jobnator.Core.Domain;
using Jobnator.Infrastructure.Sources;

namespace Jobnator.Infrastructure.Tests;

/// <summary>Parsers for Gupy, Jobrapido and Himalayas against pages saved on 2026-10-09.</summary>
public class OtherSourcesTests
{
    private static readonly DateTimeOffset FixtureDay = new(2026, 10, 10, 0, 0, 0, TimeSpan.Zero);
    private static string Fixture(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));

    [Fact]
    public void Gupy_listings_have_full_details()
    {
        var listings = GupySource.Parse(Fixture("gupy-search.html"), FixtureDay);

        Assert.NotEmpty(listings);
        var job = listings[0].Details!;
        Assert.Equal(JobSource.Gupy, job.Source);
        Assert.Contains(".NET", job.Title);
        Assert.Equal("Vetta Tecnologia", job.Company);
        Assert.Equal(WorkplaceType.Hybrid, job.KnownWorkplace);
        Assert.StartsWith("https://vetta.gupy.io/job/", job.Url);
        Assert.Equal(JobLanguage.Pt, LanguageDetector.Detect(job.Description));
        Assert.DoesNotContain("&nbsp;", job.Description);
    }

    [Fact]
    public void Gupy_skips_old_jobs() =>
        Assert.Empty(GupySource.Parse(Fixture("gupy-search.html"), FixtureDay.AddDays(400)));

    [Fact]
    public void Jobrapido_search_parses_cards()
    {
        var listings = JobrapidoSource.ParseSearch(Fixture("jobrapido-search.html"), FixtureDay);

        Assert.NotEmpty(listings);
        Assert.All(listings, l => Assert.DoesNotContain("<strong>", l.Title));
        Assert.Contains(listings, l => l.Title.Contains(".NET", StringComparison.OrdinalIgnoreCase));
        Assert.All(listings, l => Assert.StartsWith("https://it.jobrapido.com/jobpreview/", l.Url));
    }

    [Fact]
    public void Jobrapido_preview_reads_json_ld()
    {
        var listing = new Listing("4413893907486605312", "https://it.jobrapido.com/jobpreview/4413893907486605312", "x", "x", "x", null);
        var job = JobrapidoSource.ParsePreview(Fixture("jobrapido-preview.html"), listing)!;

        Assert.Equal("Software engineer", job.Title);
        Assert.Equal("ADECCO", job.Company);
        Assert.StartsWith("Treviolo", job.Location);
        Assert.Equal(new DateOnly(2026, 9, 29), job.ListedDate);
        Assert.Equal(JobLanguage.It, LanguageDetector.Detect(job.Description));
    }

    [Fact]
    public void Jobrapido_preview_without_json_ld_reads_the_page()
    {
        var listing = new Listing("363854234006847488", "https://it.jobrapido.com/jobpreview/363854234006847488", "card", "card co", "Fiorano Modenese", null);
        var job = JobrapidoSource.ParsePreview(Fixture("jobrapido-preview-no-jsonld.html"), listing)!;

        Assert.Contains(".NET", job.Title);
        Assert.Equal("Cespim Srl", job.Company);
        Assert.Contains("Software Developer", job.Description);
        Assert.Equal(new DateOnly(2026, 10, 9), job.ListedDate);
    }

    [Theory]
    [InlineData("09 ott", 2026, 10, 9)]
    [InlineData("29 set", 2026, 9, 29)]
    [InlineData("15 dic", 2025, 12, 15)] // December is in the future on 2026-10-10 → last year
    public void Jobrapido_italian_dates(string text, int y, int m, int d) =>
        Assert.Equal(new DateOnly(y, m, d), JobrapidoSource.ParseItalianDate(text, FixtureDay));

    [Fact]
    public void Himalayas_parses_remote_jobs_with_restrictions()
    {
        // The fixture's jobs are a few weeks old, so evaluate them "on the day they were published".
        var listings = HimalayasSource.Parse(Fixture("himalayas-search.json"), DateTimeOffset.FromUnixTimeSeconds(1789962228).AddHours(1));

        Assert.NotEmpty(listings);
        var job = listings[0].Details!;
        Assert.Equal(WorkplaceType.Remote, job.KnownWorkplace);
        Assert.Equal(["United States"], job.LocationRestrictions);
        Assert.False(string.IsNullOrWhiteSpace(job.Description));
    }

    [Theory]
    [InlineData("title:(C# OR .NET) OR \"Backend\"", new[] { "C#", ".NET", "Backend" })]
    [InlineData("Sviluppatore .NET", new[] { "Sviluppatore .NET" })]
    [InlineData("a OR b OR c OR d OR e", new[] { "a", "b", "c", "d" })]
    public void Splits_boolean_keywords(string keywords, string[] expected) =>
        Assert.Equal(expected, SearchTerms.Split(keywords));
}

public class TalentSourceTests
{
    private static readonly DateTimeOffset FixtureDay = new(2026, 10, 10, 0, 0, 0, TimeSpan.Zero);
    private static string Fixture(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));

    [Theory]
    [InlineData("Italy", "https://it.talent.com", "Italia")]
    [InlineData("Milano, Italia", "https://it.talent.com", "Milano, Italia")]
    [InlineData("Brazil", "https://br.talent.com", "Brasil")]
    [InlineData("European Union", "https://www.talent.com", "European Union")]
    public void Picks_country_site(string profileLocation, string baseUrl, string location) =>
        Assert.Equal((baseUrl, location), TalentSource.ResolveSite(profileLocation));

    [Fact]
    public void Parses_search_cards()
    {
        var listings = TalentSource.ParseSearch(Fixture("talent-search.html"), "https://it.talent.com", FixtureDay);

        Assert.True(listings.Count >= 10);
        var first = listings[0];
        Assert.Equal("640743672554979860", first.ExternalId);
        Assert.Equal("Junior C#.NET / Angular Developer", first.Title);
        Assert.Equal("col group", first.Company);
        Assert.Equal("Belpasso, Catania, IT", first.Location);
        Assert.Equal("https://it.talent.com/view?id=640743672554979860", first.Url);
        Assert.NotNull(first.ListedDate);
    }

    [Fact]
    public void Parses_job_page_description()
    {
        var listing = new Listing("640810279007945236", "https://it.talent.com/view?id=640810279007945236", "card title", "s you", "Cernusco sul Naviglio", null);
        var job = TalentSource.ParseView(Fixture("talent-view.html"), listing)!;

        Assert.Equal("SVILUPPATORE/SVILUPPATRICE SOFTWARE", job.Title);
        Assert.Contains("Synergie Italia", job.Description);
        Assert.Contains("\n• ", job.Description);
        Assert.Equal(JobLanguage.It, LanguageDetector.Detect(job.Description));
        Assert.Equal(WorkplaceType.Hybrid, WorkplaceClassifier.Classify(job.Title, job.Location, job.Description));
    }
}
