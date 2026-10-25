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
        risk.Property(x => x.ContextJson).HasColumnName("context_json").HasColumnType("jsonb");
        risk.ToTable("EngagementRiskProjection", t => {
            t.HasCheckConstraint("ck_engagement_context", "context_json IS NULL OR (jsonb_typeof(context_json) = 'object' AND octet_length(context_json::text) <= 16384)");
        });
        risk.Property(x => x.MembershipEndsAt).HasColumnName("membership_ends_at");
        risk.Property(x => x.Renewed).HasColumnName("renewed");

    }
}
