using BizConnect.PlatformTenant.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Configurations;

public sealed class PlanVersionFeatureConfiguration : IEntityTypeConfiguration<PlanVersionFeature>
{
    public void Configure(EntityTypeBuilder<PlanVersionFeature> builder)
    {
        builder.ToTable("plan_version_features");
        builder.HasKey(mapping => new { mapping.PlanVersionId, mapping.FeatureId });

        builder.Property(mapping => mapping.PlanVersionId)
            .HasColumnName("plan_version_id");
        builder.Property(mapping => mapping.FeatureId)
            .HasColumnName("feature_id");
        builder.Property(mapping => mapping.IsEnabled)
            .HasColumnName("is_enabled")
            .IsRequired();

        builder.HasIndex(mapping => mapping.FeatureId)
            .HasDatabaseName("ix_plan_version_features_feature_id");
    }
}
