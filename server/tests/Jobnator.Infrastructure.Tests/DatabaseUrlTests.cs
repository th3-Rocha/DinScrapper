using Jobnator.Infrastructure.Persistence;
using Npgsql;

namespace Jobnator.Infrastructure.Tests;

public class DatabaseUrlTests
{
    [Fact]
    public void Converts_neon_url_with_ssl_options()
    {
        var cs = DatabaseUrl.ToNpgsqlConnectionString(
            "postgresql://neondb_owner:s3cr%40t@ep-cool-bird-123456-pooler.eu-central-1.aws.neon.tech/neondb?sslmode=require&channel_binding=require");

        var b = new NpgsqlConnectionStringBuilder(cs);
        Assert.Equal("ep-cool-bird-123456-pooler.eu-central-1.aws.neon.tech", b.Host);
        Assert.Equal(5432, b.Port);
        Assert.Equal("neondb", b.Database);
        Assert.Equal("neondb_owner", b.Username);
        Assert.Equal("s3cr@t", b.Password);
        Assert.Equal(SslMode.Require, b.SslMode);
        Assert.Equal(ChannelBinding.Require, b.ChannelBinding);
        Assert.Equal(30, b.Timeout);
    }

    [Fact]
    public void Converts_heroku_style_url_with_port()
    {
        var b = new NpgsqlConnectionStringBuilder(
            DatabaseUrl.ToNpgsqlConnectionString("postgres://user:pass@db.example.com:6543/jobs?connect_timeout=10"));

        Assert.Equal(6543, b.Port);
        Assert.Equal("jobs", b.Database);
        Assert.Equal(10, b.Timeout);
    }

    [Fact]
    public void Maps_libpq_verify_full_sslmode()
    {
        var b = new NpgsqlConnectionStringBuilder(
            DatabaseUrl.ToNpgsqlConnectionString("postgres://u:p@h/db?sslmode=verify-full"));

        Assert.Equal(SslMode.VerifyFull, b.SslMode);
    }

    [Fact]
    public void Returns_npgsql_format_unchanged()
    {
        const string cs = "Host=db;Database=jobnator;Username=jobnator;Password=x";
        Assert.Equal(cs, DatabaseUrl.ToNpgsqlConnectionString(cs));
    }

    [Theory]
    [InlineData("postgres://user:pass@host")]
    [InlineData("postgres://")]
    public void Rejects_invalid_urls(string url) =>
        Assert.Throws<FormatException>(() => DatabaseUrl.ToNpgsqlConnectionString(url));
}
