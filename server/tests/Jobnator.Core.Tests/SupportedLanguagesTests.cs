using Jobnator.Core.Domain;

namespace Jobnator.Core.Tests;

public class SupportedLanguagesTests
{
    [Theory]
    [InlineData("en", true)]
    [InlineData("pt-BR", true)]
    [InlineData("pt-br", true)]
    [InlineData("it", true)]
    [InlineData("es", false)]
    [InlineData(null, false)]
    public void Recognizes_the_three_ui_languages(string? tag, bool expected) =>
        Assert.Equal(expected, SupportedLanguages.IsSupported(tag));
}
