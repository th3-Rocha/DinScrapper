using Jobnator.Core.Classification;
using Jobnator.Core.Domain;

namespace Jobnator.Core.Tests;

public class ClassificationTests
{
    [Theory]
    [InlineData("We are looking for a backend developer with strong experience in C# and .NET. You will work with our team on the design of APIs and services that are used by millions of users. Requirements: 5 years of experience.", JobLanguage.En)]
    [InlineData("Estamos em busca de uma pessoa desenvolvedora para atuar com C# e .NET. Você vai trabalhar com o nosso time no desenvolvimento de APIs. Requisitos: experiência com SQL e conhecimento em Azure, além de boa comunicação.", JobLanguage.Pt)]
    [InlineData("Siamo alla ricerca di uno sviluppatore con esperienza nello sviluppo di applicazioni .NET. Il candidato lavorerà con il nostro team per la progettazione delle API. Requisiti: almeno 3 anni di esperienza e conoscenza di SQL.", JobLanguage.It)]
    [InlineData("C# .NET SQL", JobLanguage.Unknown)]
    public void Detects_language(string text, JobLanguage expected) => Assert.Equal(expected, LanguageDetector.Detect(text));

    [Theory]
    [InlineData("Backend Developer (Híbrido)", "", "", WorkplaceType.Hybrid)]
    [InlineData("Dev .NET", "Brazil (Remote)", "", WorkplaceType.Remote)]
    [InlineData("Dev .NET", "Milano", "Lavoro in sede a Milano", WorkplaceType.OnSite)]
    [InlineData("Dev .NET", "São Paulo", "Modelo híbrido, 2 dias remoto", WorkplaceType.Hybrid)]
    [InlineData("Dev .NET", "São Paulo", "Nada sobre isso", WorkplaceType.Unknown)]
    [InlineData("Dev .NET", "Milano", "Possibilità di modalità di lavoro ibrida", WorkplaceType.Hybrid)]
    [InlineData("Dev .NET", "Roma", "Si lavora completamente da remoto", WorkplaceType.Remote)]
    [InlineData("Cloud Engineer", "Berlin", "Experience with hybrid cloud and remote teams", WorkplaceType.Unknown)]
    public void Classifies_workplace(string title, string location, string description, WorkplaceType expected) =>
        Assert.Equal(expected, WorkplaceClassifier.Classify(title, location, description));

    [Theory]
    [InlineData("Over 200 applicants", 201)]
    [InlineData("Mais de 200 candidaturas", 201)]
    [InlineData("Oltre 200 candidati", 201)]
    [InlineData("Be among the first 25 applicants", 25)]
    [InlineData("31 candidati", 31)]
    [InlineData("", null)]
    public void Parses_applicants(string text, int? expected) => Assert.Equal(expected, ApplicantCountParser.Parse(text));

    [Theory]
    [InlineData("6 hours ago", 6)]
    [InlineData("Há 6 horas", 6)]
    [InlineData("6 ore fa", 6)]
    [InlineData("1 day ago", 24)]
    [InlineData("2 giorni fa", 48)]
    public void Parses_posted_time(string text, int hoursAgo)
    {
        var now = new DateTimeOffset(2026, 10, 9, 12, 0, 0, TimeSpan.Zero);
        Assert.Equal(now.AddHours(-hoursAgo), PostedAtParser.Parse(text, now));
    }
}
