using BizConnect.PlatformTenant.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Configurations;

public sealed class PlanVersionQuotaConfiguration : IEntityTypeConfiguration<PlanVersionQuota>
{
    public void Configure(EntityTypeBuilder<PlanVersionQuota> builder)
    {
        builder.ToTable("plan_version_quotas");
        builder.HasKey(mapping => new { mapping.PlanVersionId, mapping.QuotaId });

        builder.Property(mapping => mapping.PlanVersionId)
            .HasColumnName("plan_version_id");
        builder.Property(mapping => mapping.QuotaId)
            .HasColumnName("quota_id");
        builder.Property(mapping => mapping.LimitValue)
            .HasColumnName("limit_value")
            .HasPrecision(20, 4)
            .IsRequired();

        builder.HasIndex(mapping => mapping.QuotaId)
            .HasDatabaseName("ix_plan_version_quotas_quota_id");
    }
}
