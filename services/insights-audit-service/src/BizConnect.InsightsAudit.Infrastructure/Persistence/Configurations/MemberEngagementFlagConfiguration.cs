using Microsoft.EntityFrameworkCore.Metadata.Builders;
using BizConnect.InsightsAudit.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Configurations;

public sealed class MemberEngagementFlagConfiguration : IEntityTypeConfiguration<MemberEngagementFlag>
{
    public void Configure(EntityTypeBuilder<MemberEngagementFlag> builder)
    {
        builder.ToTable("member_engagement_flags", t =>
        {
            t.HasCheckConstraint("ck_member_engagement_flags_classification", "classification IN ('NEEDS_ATTENTION','NORMAL','INSUFFICIENT_DATA')");
            t.HasCheckConstraint("ck_member_engagement_flags_probability", "probability IS NULL OR (probability >= 0 AND probability <= 1)");
            t.HasCheckConstraint("ck_member_engagement_flags_insufficient", "classification <> 'INSUFFICIENT_DATA' OR probability IS NULL");
            t.HasCheckConstraint("ck_member_engagement_flags_json", "jsonb_typeof(features_json) = 'object' AND jsonb_typeof(reasons_json) = 'array' AND octet_length(features_json::text) <= 4096 AND octet_length(reasons_json::text) <= 4096");
        });
        builder.HasKey(x => x.FlagId);
        ConfigurationColumns.Snake(builder.Metadata);
        builder.Property(x => x.Classification).HasConversion<string>().HasMaxLength(24);
        builder.Property(x => x.Probability).HasPrecision(5, 4);
        builder.Property(x => x.FeaturesJson).HasColumnType("jsonb");
        builder.Property(x => x.ReasonsJson).HasColumnType("jsonb");
        builder.HasOne<EngagementEvaluation>().WithMany().HasForeignKey(x => x.EvaluationId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => new { x.TenantId, x.CompanyId, x.PeriodDate }).IsUnique();
        builder.HasIndex(x => new { x.TenantId, x.PeriodDate, x.Classification });
    }
}
