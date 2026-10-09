using Jobnator.Core.Domain;
using Microsoft.EntityFrameworkCore;

namespace Jobnator.Infrastructure.Persistence;

public class JobnatorDbContext(DbContextOptions<JobnatorDbContext> options) : DbContext(options)
{
    /// <summary>
    /// v2 shares the Neon database with v1's tables, so it keeps its own migration history
    /// instead of EF's default <c>__EFMigrationsHistory</c> (which holds v1's migrations).
    /// </summary>
    public const string MigrationsHistoryTable = "__jobnator_migrations";

    public DbSet<SearchProfile> Profiles => Set<SearchProfile>();
    public DbSet<Job> Jobs => Set<Job>();
    public DbSet<FilterRule> Rules => Set<FilterRule>();
    public DbSet<ScrapeRun> ScrapeRuns => Set<ScrapeRun>();
    public DbSet<FailedPageSnapshot> FailedPageSnapshots => Set<FailedPageSnapshot>();
    public DbSet<Device> Devices => Set<Device>();
    public DbSet<AppSettings> Settings => Set<AppSettings>();
    public DbSet<SeenPosting> SeenPostings => Set<SeenPosting>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(JobnatorDbContext).Assembly);
}
