using System.Text.Json;
using Jobnator.Core.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Jobnator.Infrastructure.Persistence.Configurations;

internal sealed class SearchProfileConfiguration : IEntityTypeConfiguration<SearchProfile>
{
    public void Configure(EntityTypeBuilder<SearchProfile> b)
    {
        b.Property(p => p.Name).HasMaxLength(100);
        b.Property(p => p.Keywords).HasMaxLength(500);
        b.Property(p => p.Location).HasMaxLength(200);
    }
}

internal sealed class JobConfiguration : IEntityTypeConfiguration<Job>
{
    public void Configure(EntityTypeBuilder<Job> b)
    {
        b.HasIndex(j => new { j.Source, j.ExternalId }).IsUnique();
        b.Property(j => j.ExternalId).HasMaxLength(300);
        b.HasIndex(j => new { j.Status, j.ScrapedAt });
        b.HasIndex(j => j.Company);
        b.HasIndex(j => j.DuplicateKey);
        b.HasIndex(j => j.NotifiedAt);
        b.Property(j => j.DuplicateKey).HasMaxLength(800);

        b.Property(j => j.Title).HasMaxLength(500);
        b.Property(j => j.Company).HasMaxLength(300);
        b.Property(j => j.Location).HasMaxLength(300);
        b.Property(j => j.EmploymentType).HasMaxLength(100);
        b.Property(j => j.ApplicantCountRaw).HasMaxLength(100);
        b.Property(j => j.Url).HasMaxLength(1000);
        b.Property(j => j.Note).HasMaxLength(4000);

        b.Ignore(j => j.IsKept);

        b.HasOne(j => j.Profile).WithMany().HasForeignKey(j => j.ProfileId).OnDelete(DeleteBehavior.SetNull);
    }
}

internal sealed class FilterRuleConfiguration : IEntityTypeConfiguration<FilterRule>
{
    public void Configure(EntityTypeBuilder<FilterRule> b)
    {
        b.Property(r => r.Value).HasMaxLength(500);
        b.HasOne(r => r.Profile).WithMany().HasForeignKey(r => r.ProfileId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class ScrapeRunConfiguration : IEntityTypeConfiguration<ScrapeRun>
{
    public void Configure(EntityTypeBuilder<ScrapeRun> b)
    {
        b.HasIndex(r => r.StartedAt);
        b.HasOne(r => r.Profile).WithMany().HasForeignKey(r => r.ProfileId).OnDelete(DeleteBehavior.SetNull);

        b.Property(r => r.FilteredByReason)
            .HasColumnType("jsonb")
            .HasConversion(
                v => JsonSerializer.Serialize(v, JsonSerializerOptions.Default),
                v => JsonSerializer.Deserialize<Dictionary<string, int>>(v, JsonSerializerOptions.Default) ?? new(),
                new ValueComparer<Dictionary<string, int>>(
                    (a, c) => a!.Count == c!.Count && !a.Except(c).Any(),
                    v => v.Aggregate(0, (h, kv) => HashCode.Combine(h, kv.Key, kv.Value)),
                    v => new Dictionary<string, int>(v)));
    }
}

internal sealed class FailedPageSnapshotConfiguration : IEntityTypeConfiguration<FailedPageSnapshot>
{
    public void Configure(EntityTypeBuilder<FailedPageSnapshot> b)
    {
        b.HasIndex(s => s.CapturedAt);
        b.Property(s => s.Url).HasMaxLength(1000);
        b.Property(s => s.Reason).HasMaxLength(500);
    }
}

internal sealed class DeviceConfiguration : IEntityTypeConfiguration<Device>
{
    public void Configure(EntityTypeBuilder<Device> b)
    {
        b.HasIndex(d => d.PushToken).IsUnique();
        b.Property(d => d.Name).HasMaxLength(100);
        b.Property(d => d.Platform).HasMaxLength(20);
        b.Property(d => d.PushToken).HasMaxLength(200);
        b.Property(d => d.Language).HasMaxLength(10);
    }
}

internal sealed class AppSettingsConfiguration : IEntityTypeConfiguration<AppSettings>
{
    public void Configure(EntityTypeBuilder<AppSettings> b)
    {
        b.ToTable("app_settings");
        b.Property(s => s.Id).ValueGeneratedNever();
        b.Property(s => s.Language).HasMaxLength(10);
        b.Property(s => s.TimeZone).HasMaxLength(64);
    }
}

internal sealed class SeenPostingConfiguration : IEntityTypeConfiguration<SeenPosting>
{
    public void Configure(EntityTypeBuilder<SeenPosting> b)
    {
        b.HasKey(s => new { s.Source, s.ExternalId });
        b.Property(s => s.ExternalId).HasMaxLength(300);
        b.Property(s => s.Reason).HasMaxLength(50);
        b.HasIndex(s => s.SeenAt);
    }
}
