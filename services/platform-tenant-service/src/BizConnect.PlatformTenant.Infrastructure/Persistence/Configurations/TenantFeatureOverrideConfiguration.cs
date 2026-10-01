using BizConnect.PlatformTenant.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Configurations;

public sealed class TenantFeatureOverrideConfiguration
    : IEntityTypeConfiguration<TenantFeatureOverride>
{
    public void Configure(EntityTypeBuilder<TenantFeatureOverride> builder)
    {
        builder.ToTable("tenant_feature_overrides");
        builder.HasKey(item => item.OverrideId);
        builder.Property(item => item.OverrideId).HasColumnName("override_id").ValueGeneratedNever();
        builder.Property(item => item.TenantId).HasColumnName("tenant_id");
        builder.Property(item => item.FeatureId).HasColumnName("feature_id");
        builder.Property(item => item.IsEnabled).HasColumnName("is_enabled");
        builder.Property(item => item.Reason).HasColumnName("reason").IsRequired();
        builder.Property(item => item.EffectiveFrom).HasColumnName("effective_from").HasColumnType("timestamp with time zone");
        builder.Property(item => item.EffectiveTo).HasColumnName("effective_to").HasColumnType("timestamp with time zone");
        builder.Property(item => item.CreatedByAccountId).HasColumnName("created_by_account_id");
        builder.Property(item => item.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone");
        builder.HasOne(item => item.Tenant).WithMany().HasForeignKey(item => item.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(item => item.Feature).WithMany().HasForeignKey(item => item.FeatureId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(item => new { item.TenantId, item.FeatureId, item.EffectiveFrom })
            .HasDatabaseName("ix_tenant_feature_overrides_tenant_feature_from");
    }
}
