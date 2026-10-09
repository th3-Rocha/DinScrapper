using Jobnator.Core.Domain;
using Microsoft.EntityFrameworkCore;

namespace Jobnator.Infrastructure.Persistence;

public class JobnatorDbContext(DbContextOptions<JobnatorDbContext> options) : DbContext(options)
{
    public DbSet<SearchProfile> Profiles => Set<SearchProfile>();
    public DbSet<Job> Jobs => Set<Job>();
    public DbSet<FilterRule> Rules => Set<FilterRule>();
    public DbSet<ScrapeRun> ScrapeRuns => Set<ScrapeRun>();
    public DbSet<FailedPageSnapshot> FailedPageSnapshots => Set<FailedPageSnapshot>();
    public DbSet<Device> Devices => Set<Device>();
    public DbSet<AppSettings> Settings => Set<AppSettings>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(JobnatorDbContext).Assembly);
}
