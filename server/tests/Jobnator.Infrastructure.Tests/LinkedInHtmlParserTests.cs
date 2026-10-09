using Jobnator.Core.Classification;
using Jobnator.Core.Domain;
using Jobnator.Infrastructure.Scraping;

namespace Jobnator.Infrastructure.Tests;

/// <summary>Real LinkedIn guest pages saved in Fixtures/. If LinkedIn changes its HTML, refresh them.</summary>
public class LinkedInHtmlParserTests
{
    private static string Fixture(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));
    private static readonly SearchCard Card = new(4475230910, "https://br.linkedin.com/jobs/view/x-4475230910", "Card title", "Card company", "Card location", null);

    [Fact]
    public void Parses_search_results()
    {
        var cards = LinkedInHtmlParser.ParseSearchResults(Fixture("search-results.html"));

        Assert.True(cards.Count >= 5);
        var first = cards[0];
        Assert.Equal(4475230910, first.LinkedInId);
        Assert.Equal("Desenvolvedor .NET Sênior", first.Title);
        Assert.Equal("Performa_IT", first.Company);
        Assert.Equal("São Paulo, São Paulo, Brazil", first.Location);
        Assert.DoesNotContain("?", first.Url);
        Assert.NotNull(first.ListedDate);
    }

    [Theory]
    [InlineData("job-en.html")]
    [InlineData("job-pt.html")]
    public void Parses_posting_with_english_and_portuguese_labels(string file)
    {
        var job = LinkedInHtmlParser.ParseJobPosting(Fixture(file), Card)!;

        Assert.Equal("Desenvolvedor .NET Sênior", job.Title);
        Assert.Equal("Performa_IT", job.Company);
        Assert.StartsWith("São Paulo", job.Location); // the PT page localizes it to "São Paulo, SP"
        Assert.Equal(25, ApplicantCountParser.Parse(job.ApplicantsText));
        Assert.NotNull(PostedAtParser.Parse(job.PostedText, DateTimeOffset.UtcNow));
        Assert.False(string.IsNullOrEmpty(job.EmploymentType));
        Assert.Contains("\n", job.Description);
        Assert.Equal(JobLanguage.Pt, LanguageDetector.Detect(job.Description));
    }

    [Fact]
    public void Parses_posting_with_italian_labels()
    {
        var job = LinkedInHtmlParser.ParseJobPosting(Fixture("job-it.html"), Card)!;

        Assert.Equal("Senior .NET Developer", job.Title);
        Assert.Equal(31, ApplicantCountParser.Parse(job.ApplicantsText));
        Assert.Equal(DateTimeOffset.UtcNow.AddDays(-2).Date, PostedAtParser.Parse(job.PostedText, DateTimeOffset.UtcNow)!.Value.Date);
        Assert.False(string.IsNullOrEmpty(job.EmploymentType));
        Assert.NotEqual(JobLanguage.Unknown, LanguageDetector.Detect(job.Description));
    }

    [Fact]
    public void Returns_null_for_non_job_pages() =>
        Assert.Null(LinkedInHtmlParser.ParseJobPosting("<html><body><h1>Security check</h1></body></html>", Card));
}
