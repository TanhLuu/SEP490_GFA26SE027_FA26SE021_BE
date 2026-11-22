using Microsoft.EntityFrameworkCore.Metadata.Builders;
using BizConnect.InsightsAudit.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Configurations;

public sealed class EngagementTenantSettingsConfiguration : IEntityTypeConfiguration<EngagementTenantSettings>
{
    public void Configure(EntityTypeBuilder<EngagementTenantSettings> builder)
    {
        builder.ToTable("engagement_tenant_settings", t =>
            t.HasCheckConstraint("ck_engagement_tenant_settings_threshold", "threshold IS NULL OR (threshold >= 0.05 AND threshold <= 0.95)"));
        builder.HasKey(x => x.TenantId);
        ConfigurationColumns.Snake(builder.Metadata);
        builder.Property(x => x.TenantId).ValueGeneratedNever();
        builder.Property(x => x.Threshold).HasPrecision(3, 2);
        builder.Property(x => x.Version).IsConcurrencyToken();
        builder.HasIndex(x => x.ShareForTraining).HasFilter("share_for_training");
    }
}
