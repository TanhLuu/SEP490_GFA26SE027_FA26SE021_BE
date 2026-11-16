using Microsoft.EntityFrameworkCore.Metadata.Builders;
using BizConnect.InsightsAudit.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Configurations;

public sealed class EngagementNarrativeJobConfiguration : IEntityTypeConfiguration<EngagementNarrativeJob>
{
    public void Configure(EntityTypeBuilder<EngagementNarrativeJob> builder)
    {
        builder.ToTable("EngagementNarrativeJob", t =>
        {
            t.HasCheckConstraint("ck_engagement_narrative_job_status", "status IN ('QUEUED','RUNNING','SUCCEEDED','FAILED')");
            t.HasCheckConstraint("ck_engagement_assessment_json", "assessment_json IS NULL OR (jsonb_typeof(assessment_json) = 'object' AND octet_length(assessment_json::text) <= 32768)");
            t.HasCheckConstraint("ck_engagement_narrative_rationale_source", "rationale_source IS NULL OR rationale_source IN ('AI','RULES')");
            t.HasCheckConstraint("ck_engagement_narrative_job_attempts", "attempts >= 0");
            t.HasCheckConstraint("ck_engagement_narrative_job_preparation", "(prepared_summary_json IS NULL AND subject_version IS NULL AND expected_level IS NULL) OR (prepared_summary_json IS NOT NULL AND subject_version IS NOT NULL AND expected_level IS NOT NULL AND expected_level IN ('LOW','MEDIUM','HIGH','UNKNOWN'))");
            t.HasCheckConstraint("ck_engagement_narrative_job_result", "status <> 'SUCCEEDED' OR (analysis_id IS NOT NULL AND engagement_level IS NOT NULL AND engagement_level IN ('LOW','MEDIUM','HIGH','UNKNOWN') AND rationale_text IS NOT NULL AND duplicate IS NOT NULL)");
        });
        builder.HasKey(x => x.JobId);
        foreach (var property in builder.Metadata.GetProperties())
            property.SetColumnName(System.Text.Json.JsonNamingPolicy.SnakeCaseLower.ConvertName(property.Name));
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.PreparedSummaryJson).HasMaxLength(16384);
        builder.Property(x => x.SubjectVersion).HasMaxLength(64);
        builder.Property(x => x.ExpectedLevel).HasMaxLength(16);
        builder.Property(x => x.EngagementLevel).HasMaxLength(16);
        builder.Property(x => x.AssessmentJson).HasColumnType("jsonb");
        builder.Property(x => x.RationaleText).HasMaxLength(8000);
        builder.Property(x => x.RationaleSource).HasConversion<string>().HasMaxLength(8);
        builder.Property(x => x.ErrorCode).HasMaxLength(100);
        builder.HasIndex(x => new { x.TenantId, x.RequestedByAccountId, x.ClientRequestId }).IsUnique();
        builder.HasIndex(x => new { x.Status, x.LeaseUntil, x.RequestedAt });
        builder.HasIndex(x => x.CompletedAt);
    }
}
