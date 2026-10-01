using BizConnect.PlatformTenant.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Configurations;

public sealed class TenantQuotaOverrideConfiguration
    : IEntityTypeConfiguration<TenantQuotaOverride>
{
    public void Configure(EntityTypeBuilder<TenantQuotaOverride> builder)
    {
        builder.ToTable("tenant_quota_overrides");
        builder.HasKey(item => item.OverrideId);
        builder.Property(item => item.OverrideId).HasColumnName("override_id").ValueGeneratedNever();
        builder.Property(item => item.TenantId).HasColumnName("tenant_id");
        builder.Property(item => item.QuotaId).HasColumnName("quota_id");
        builder.Property(item => item.LimitValue).HasColumnName("limit_value").HasPrecision(20, 4);
        builder.Property(item => item.Reason).HasColumnName("reason").IsRequired();
        builder.Property(item => item.EffectiveFrom).HasColumnName("effective_from").HasColumnType("timestamp with time zone");
        builder.Property(item => item.EffectiveTo).HasColumnName("effective_to").HasColumnType("timestamp with time zone");
        builder.Property(item => item.CreatedByAccountId).HasColumnName("created_by_account_id");
        builder.Property(item => item.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone");
        builder.HasOne(item => item.Tenant).WithMany().HasForeignKey(item => item.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(item => item.Quota).WithMany().HasForeignKey(item => item.QuotaId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(item => new { item.TenantId, item.QuotaId, item.EffectiveFrom })
            .HasDatabaseName("ix_tenant_quota_overrides_tenant_quota_from");
    }
}
