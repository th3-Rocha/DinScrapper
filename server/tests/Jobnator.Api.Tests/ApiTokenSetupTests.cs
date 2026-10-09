using Jobnator.Api.Auth;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace Jobnator.Api.Tests;

public class ApiTokenSetupTests
{
    private sealed class Env(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "test";
        public string ContentRootPath { get; set; } = "/";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    [Fact]
    public void Production_without_token_fails() =>
        Assert.Throws<InvalidOperationException>(() => ApiTokenSetup.Resolve(null, new Env("Production"), out _));

    [Fact]
    public void Short_token_fails() =>
        Assert.Throws<InvalidOperationException>(() => ApiTokenSetup.Resolve("short", new Env("Production"), out _));

    [Fact]
    public void Development_generates_token_when_missing()
    {
        var token = ApiTokenSetup.Resolve("", new Env("Development"), out var generated);

        Assert.True(generated);
        Assert.Equal(64, token.Length);
    }
}
