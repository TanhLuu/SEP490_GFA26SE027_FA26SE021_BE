using Microsoft.EntityFrameworkCore.Metadata.Builders;
using BizConnect.InsightsAudit.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Configurations;

public sealed class EngagementEvaluationConfiguration : IEntityTypeConfiguration<EngagementEvaluation>
{
    public void Configure(EntityTypeBuilder<EngagementEvaluation> builder)
    {
        builder.ToTable("engagement_evaluations", t =>
        {
            t.HasCheckConstraint("ck_engagement_evaluations_counts", "members >= 0 AND needs_attention >= 0 AND insufficient_data >= 0 AND skipped >= 0 AND needs_attention + insufficient_data <= members");
            t.HasCheckConstraint("ck_engagement_evaluations_window", "window_start < window_end");
            t.HasCheckConstraint("ck_engagement_evaluations_model", "(model_version IS NULL AND algorithm IS NULL AND model_json IS NULL) OR (model_version IS NOT NULL AND algorithm IN ('logistic_regression','random_forest') AND jsonb_typeof(model_json) = 'object')");
        });
        builder.HasKey(x => x.EvaluationId);
        ConfigurationColumns.Snake(builder.Metadata);
        builder.Property(x => x.ModelVersion).HasMaxLength(64);
        builder.Property(x => x.Algorithm).HasMaxLength(32);
        builder.Property(x => x.ModelJson).HasColumnType("jsonb");
        builder.HasIndex(x => new { x.TenantId, x.PeriodDate }).IsUnique();
    }
}
