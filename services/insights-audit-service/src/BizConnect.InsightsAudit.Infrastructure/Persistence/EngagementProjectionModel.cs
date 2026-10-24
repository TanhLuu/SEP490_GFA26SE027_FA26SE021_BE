using BizConnect.InsightsAudit.Domain;
using BizConnect.InsightsAudit.Domain.Entities;
using Microsoft.EntityFrameworkCore;
namespace BizConnect.InsightsAudit.Infrastructure.Persistence;

/// <summary>Remaining member snapshot metadata; no scoring policy or signal catalogue.</summary>
public static class EngagementProjectionModel
{
    public static void Configure(ModelBuilder m)
    {
        var risk = m.Entity<EngagementRiskProjection>();
        risk.Property(x => x.RiskProbability).HasColumnName("risk_probability").HasPrecision(9, 8);
        risk.Property(x => x.ContextJson).HasColumnName("context_json").HasColumnType("jsonb");
        risk.Property(x => x.MlModelVersion).HasColumnName("ml_model_version").HasMaxLength(128);
        risk.Property(x => x.MlStatus).HasColumnName("ml_status").HasMaxLength(32);
        risk.ToTable("EngagementRiskProjection", t => {
            t.HasCheckConstraint("ck_engagement_ml_probability", EngagementMlRules.CheckSql);
            t.HasCheckConstraint("ck_engagement_context", "context_json IS NULL OR (jsonb_typeof(context_json) = 'object' AND octet_length(context_json::text) <= 16384)");
        });
        risk.Property(x => x.AvailablePoints).HasColumnName("available_points").HasPrecision(12, 2);
        risk.Property(x => x.RenewalStatus).HasColumnName("renewal_status").HasMaxLength(16).HasDefaultValue("NONE");
        risk.Property(x => x.MembershipEndsAt).HasColumnName("membership_ends_at");
        risk.Property(x => x.Renewed).HasColumnName("renewed");
        risk.Property(x => x.PolicyVersion).HasColumnName("policy_version").HasMaxLength(64);
        risk.Property(x => x.WindowDays).HasColumnName("window_days");
        risk.Property(x => x.ContributionsJson).HasColumnName("contributions").HasColumnType("jsonb");
        risk.Property(x => x.HighRiskNotifiedAt).HasColumnName("high_risk_notified_at");

    }
}
