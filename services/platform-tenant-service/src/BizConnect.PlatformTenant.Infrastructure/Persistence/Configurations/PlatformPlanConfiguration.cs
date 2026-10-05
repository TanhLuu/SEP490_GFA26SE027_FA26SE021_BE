using BizConnect.PlatformTenant.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Configurations;

public sealed class PlatformPlanConfiguration : IEntityTypeConfiguration<PlatformPlan>
{
    public void Configure(EntityTypeBuilder<PlatformPlan> builder)
    {
        builder.ToTable("platform_plans");
        builder.HasKey(plan => plan.PlanId);

        builder.Property(plan => plan.PlanId).HasColumnName("plan_id");
        builder.Property(plan => plan.Code)
            .HasColumnName("code")
            .HasMaxLength(80)
            .IsRequired();
        builder.Property(plan => plan.Name)
            .HasColumnName("name")
            .HasMaxLength(150)
            .IsRequired();
        builder.Property(plan => plan.Description).HasColumnName("description");
        builder.Property(plan => plan.Status)
            .HasColumnName("status")
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();
        builder.Property(plan => plan.CreatedAt)
            .HasColumnName("created_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.HasIndex(plan => plan.Code)
            .IsUnique()
            .HasDatabaseName("ux_platform_plans_code");

        builder.HasMany(plan => plan.Versions)
            .WithOne(version => version.Plan)
            .HasForeignKey(version => version.PlanId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
