using BizConnect.PlatformTenant.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Configurations;

public sealed class TenantUsageSnapshotConfiguration
    : IEntityTypeConfiguration<TenantUsageSnapshot>
{
    public void Configure(EntityTypeBuilder<TenantUsageSnapshot> builder)
    {
        builder.ToTable("tenant_usage_snapshots");
        builder.HasKey(item => item.UsageSnapshotId);
        builder.Property(item => item.UsageSnapshotId).HasColumnName("usage_snapshot_id").ValueGeneratedNever();
        builder.Property(item => item.TenantId).HasColumnName("tenant_id");
        builder.Property(item => item.QuotaId).HasColumnName("quota_id");
        builder.Property(item => item.UsageValue).HasColumnName("usage_value").HasPrecision(20, 4);
        builder.Property(item => item.PeriodStart).HasColumnName("period_start").HasColumnType("timestamp with time zone");
        builder.Property(item => item.PeriodEnd).HasColumnName("period_end").HasColumnType("timestamp with time zone");
        builder.Property(item => item.CapturedAt).HasColumnName("captured_at").HasColumnType("timestamp with time zone");
        builder.HasOne(item => item.Tenant).WithMany().HasForeignKey(item => item.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(item => item.Quota).WithMany().HasForeignKey(item => item.QuotaId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(item => new { item.TenantId, item.QuotaId, item.PeriodEnd })
            .HasDatabaseName("ix_tenant_usage_snapshots_tenant_quota_period_end");
    }
}
