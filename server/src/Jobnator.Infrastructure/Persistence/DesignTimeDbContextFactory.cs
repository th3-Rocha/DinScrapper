using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Jobnator.Infrastructure.Persistence;

/// <summary>Used only by <c>dotnet ef</c>. Adding migrations doesn't connect, so a placeholder is enough.</summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<JobnatorDbContext>
{
    public JobnatorDbContext CreateDbContext(string[] args)
    {
        var databaseUrl = Environment.GetEnvironmentVariable("DATABASE_URL")
            ?? "Host=localhost;Port=5433;Database=jobnator;Username=jobnator;Password=jobnator";

        var options = new DbContextOptionsBuilder<JobnatorDbContext>()
            .UseNpgsql(DatabaseUrl.ToNpgsqlConnectionString(databaseUrl),
                npgsql => npgsql.MigrationsHistoryTable(JobnatorDbContext.MigrationsHistoryTable))
            .UseSnakeCaseNamingConvention()
            .Options;

        return new JobnatorDbContext(options);
    }
}
