using Microsoft.EntityFrameworkCore.Metadata.Builders;
using BizConnect.InsightsAudit.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Configurations;

public sealed class EngagementScheduleSettingsConfiguration : IEntityTypeConfiguration<EngagementScheduleSettings>
{
    public void Configure(EntityTypeBuilder<EngagementScheduleSettings> builder)
    {
        builder.ToTable("engagement_schedule_settings", t =>
        {
            t.HasCheckConstraint("ck_engagement_schedule_singleton", "settings_id = 1");
            t.HasCheckConstraint("ck_engagement_schedule_interval", "interval_hours BETWEEN 1 AND 168");
            t.HasCheckConstraint("ck_engagement_schedule_hour", "run_at_hour BETWEEN 0 AND 23");
            t.HasCheckConstraint("ck_engagement_schedule_threshold", "threshold BETWEEN 0.05 AND 0.95");
        });
        builder.HasKey(x => x.SettingsId);
        ConfigurationColumns.Snake(builder.Metadata);
        builder.Property(x => x.SettingsId).ValueGeneratedNever();
        builder.Property(x => x.Threshold).HasPrecision(3, 2);
        builder.Property(x => x.Version).IsConcurrencyToken();
    }
}
