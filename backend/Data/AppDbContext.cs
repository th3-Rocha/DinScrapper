using Microsoft.EntityFrameworkCore;
using Backend.Models;

namespace Backend.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<JobListing> Jobs => Set<JobListing>();

    public DbSet<SearchSettings> SearchSettings => Set<SearchSettings>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<JobListing>()
            .HasIndex(j => j.Link)
            .IsUnique();
    }
}
