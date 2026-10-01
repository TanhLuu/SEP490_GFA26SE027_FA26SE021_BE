using BizConnect.PlatformTenant.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Configurations;

public sealed class FeatureDefinitionConfiguration : IEntityTypeConfiguration<FeatureDefinition>
{
    public void Configure(EntityTypeBuilder<FeatureDefinition> builder)
    {
        builder.ToTable("feature_definitions");
        builder.HasKey(feature => feature.FeatureId);

        builder.Property(feature => feature.FeatureId).HasColumnName("feature_id");
        builder.Property(feature => feature.Code)
            .HasColumnName("code")
            .HasMaxLength(120)
            .IsRequired();
        builder.Property(feature => feature.Name)
            .HasColumnName("name")
            .HasMaxLength(150)
            .IsRequired();
        builder.Property(feature => feature.Description).HasColumnName("description");
        builder.Property(feature => feature.Status)
            .HasColumnName("status")
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        builder.HasIndex(feature => feature.Code)
            .IsUnique()
            .HasDatabaseName("ux_feature_definitions_code");

        builder.HasMany(feature => feature.PlanVersions)
            .WithOne(mapping => mapping.Feature)
            .HasForeignKey(mapping => mapping.FeatureId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
