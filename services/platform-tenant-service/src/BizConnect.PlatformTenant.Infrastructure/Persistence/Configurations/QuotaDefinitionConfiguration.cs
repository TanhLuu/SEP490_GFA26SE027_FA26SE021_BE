using BizConnect.PlatformTenant.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Configurations;

public sealed class QuotaDefinitionConfiguration : IEntityTypeConfiguration<QuotaDefinition>
{
    public void Configure(EntityTypeBuilder<QuotaDefinition> builder)
    {
        builder.ToTable("quota_definitions");
        builder.HasKey(quota => quota.QuotaId);

        builder.Property(quota => quota.QuotaId).HasColumnName("quota_id");
        builder.Property(quota => quota.Code)
            .HasColumnName("code")
            .HasMaxLength(120)
            .IsRequired();
        builder.Property(quota => quota.Name)
            .HasColumnName("name")
            .HasMaxLength(150)
            .IsRequired();
        builder.Property(quota => quota.Unit)
            .HasColumnName("unit")
            .HasMaxLength(40)
            .IsRequired();
        builder.Property(quota => quota.Description).HasColumnName("description");

        builder.HasIndex(quota => quota.Code)
            .IsUnique()
            .HasDatabaseName("ux_quota_definitions_code");

        builder.HasMany(quota => quota.PlanVersions)
            .WithOne(mapping => mapping.Quota)
            .HasForeignKey(mapping => mapping.QuotaId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
