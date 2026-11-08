using BizConnect.InsightsAudit.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.InsightsAudit.Infrastructure.Persistence;

internal static class EngagementFlagModel
{
    public static void Configure(ModelBuilder model)
    {
        var evaluation = model.Entity<EngagementEvaluation>();
        evaluation.ToTable("engagement_evaluations", t =>
        {
            t.HasCheckConstraint("ck_engagement_evaluations_counts", "members >= 0 AND needs_attention >= 0 AND insufficient_data >= 0 AND skipped >= 0 AND needs_attention + insufficient_data <= members");
            t.HasCheckConstraint("ck_engagement_evaluations_window", "window_start < window_end");
            t.HasCheckConstraint("ck_engagement_evaluations_model", "(model_version IS NULL AND algorithm IS NULL AND model_json IS NULL) OR (model_version IS NOT NULL AND algorithm IN ('logistic_regression','random_forest') AND jsonb_typeof(model_json) = 'object')");
        });
        evaluation.HasKey(x => x.EvaluationId);
        Snake(evaluation.Metadata);
        evaluation.Property(x => x.ModelVersion).HasMaxLength(64);
        evaluation.Property(x => x.Algorithm).HasMaxLength(32);
        evaluation.Property(x => x.ModelJson).HasColumnType("jsonb");
        evaluation.HasIndex(x => new { x.TenantId, x.PeriodDate }).IsUnique();

        var flag = model.Entity<MemberEngagementFlag>();
        flag.ToTable("member_engagement_flags", t =>
        {
            t.HasCheckConstraint("ck_member_engagement_flags_classification", "classification IN ('NEEDS_ATTENTION','NORMAL','INSUFFICIENT_DATA')");
            t.HasCheckConstraint("ck_member_engagement_flags_probability", "probability IS NULL OR (probability >= 0 AND probability <= 1)");
            t.HasCheckConstraint("ck_member_engagement_flags_insufficient", "classification <> 'INSUFFICIENT_DATA' OR probability IS NULL");
            t.HasCheckConstraint("ck_member_engagement_flags_json", "jsonb_typeof(features_json) = 'object' AND jsonb_typeof(reasons_json) = 'array' AND octet_length(features_json::text) <= 4096 AND octet_length(reasons_json::text) <= 4096");
        });
        flag.HasKey(x => x.FlagId);
        Snake(flag.Metadata);
        flag.Property(x => x.Classification).HasConversion<string>().HasMaxLength(24);
        flag.Property(x => x.Probability).HasPrecision(5, 4);
        flag.Property(x => x.FeaturesJson).HasColumnType("jsonb");
        flag.Property(x => x.ReasonsJson).HasColumnType("jsonb");
        flag.HasOne<EngagementEvaluation>().WithMany().HasForeignKey(x => x.EvaluationId).OnDelete(DeleteBehavior.Cascade);
        flag.HasIndex(x => new { x.TenantId, x.CompanyId, x.PeriodDate }).IsUnique();
        flag.HasIndex(x => new { x.TenantId, x.PeriodDate, x.Classification });

        var schedule = model.Entity<EngagementScheduleSettings>();
        schedule.ToTable("engagement_schedule_settings", t =>
        {
            t.HasCheckConstraint("ck_engagement_schedule_singleton", "settings_id = 1");
            t.HasCheckConstraint("ck_engagement_schedule_interval", "interval_hours BETWEEN 1 AND 168");
            t.HasCheckConstraint("ck_engagement_schedule_hour", "run_at_hour BETWEEN 0 AND 23");
        });
        schedule.HasKey(x => x.SettingsId);
        Snake(schedule.Metadata);
        schedule.Property(x => x.SettingsId).ValueGeneratedNever();
        schedule.Property(x => x.Version).IsConcurrencyToken();
        // Daily at 02:00 Vietnam time until Super Admin changes it.
        schedule.HasData(new EngagementScheduleSettings { SettingsId = EngagementScheduleSettings.SingletonId, Enabled = true, IntervalHours = 24,
            RunAtHour = 2, UpdatedAt = new DateTimeOffset(2026, 11, 8, 0, 0, 0, TimeSpan.Zero), Version = 1 });

        var tenant = model.Entity<EngagementTenantSettings>();
        tenant.ToTable("engagement_tenant_settings", t =>
            t.HasCheckConstraint("ck_engagement_tenant_settings_threshold", "threshold IS NULL OR (threshold >= 0.05 AND threshold <= 0.95)"));
        tenant.HasKey(x => x.TenantId);
        Snake(tenant.Metadata);
        tenant.Property(x => x.TenantId).ValueGeneratedNever();
        tenant.Property(x => x.Threshold).HasPrecision(3, 2);
        tenant.Property(x => x.Version).IsConcurrencyToken();
        tenant.HasIndex(x => x.ShareForTraining).HasFilter("share_for_training");
    }

    private static void Snake(Microsoft.EntityFrameworkCore.Metadata.IMutableEntityType entity)
    {
        foreach (var property in entity.GetProperties())
            property.SetColumnName(System.Text.Json.JsonNamingPolicy.SnakeCaseLower.ConvertName(property.Name));
    }
}
