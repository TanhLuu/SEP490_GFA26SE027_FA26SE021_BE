using BizConnect.PlatformTenant.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Configurations;

public sealed class PlanVersionConfiguration : IEntityTypeConfiguration<PlanVersion>
{
    public void Configure(EntityTypeBuilder<PlanVersion> builder)
    {
        builder.ToTable("plan_versions", table => table.HasCheckConstraint("ck_plan_versions_billing_period",
            "billing_period IN ('MONTHLY', 'YEARLY')"));
        builder.HasKey(version => version.PlanVersionId);

        builder.Property(version => version.PlanVersionId).HasColumnName("plan_version_id");
        builder.Property(version => version.PlanId)
            .HasColumnName("plan_id")
            .IsRequired();
        builder.Property(version => version.VersionNo)
            .HasColumnName("version_no")
            .IsRequired();
        builder.Property(version => version.PriceAmount)
            .HasColumnName("price_amount")
            .HasPrecision(18, 2)
            .IsRequired();
        builder.Property(version => version.BillingPeriod)
            .HasColumnName("billing_period")
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();
        builder.Property(version => version.EffectiveFrom)
            .HasColumnName("effective_from")
            .HasColumnType("timestamp with time zone")
            .IsRequired();
        builder.Property(version => version.EffectiveTo)
            .HasColumnName("effective_to")
            .HasColumnType("timestamp with time zone");
        builder.Property(version => version.CreatedAt)
            .HasColumnName("created_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.Ignore(version => version.AiModels);
        builder.Property(version => version.AiModelPolicyJson).HasColumnName("ai_model_policy_json").HasColumnType("text");
        builder.HasIndex(version => new { version.PlanId, version.VersionNo })
            .IsUnique()
            .HasDatabaseName("ux_plan_versions_plan_id_version_no");

        builder.HasMany(version => version.Features)
            .WithOne(feature => feature.PlanVersion)
            .HasForeignKey(feature => feature.PlanVersionId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(version => version.Quotas)
            .WithOne(quota => quota.PlanVersion)
            .HasForeignKey(quota => quota.PlanVersionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
