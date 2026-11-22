using BizConnect.InsightsAudit.Domain.Enums;

namespace BizConnect.InsightsAudit.Domain.Entities;

/// <summary>A member's classification in one evaluation, with the counts it was made from and the reasons shown.</summary>
public sealed class MemberEngagementFlag
{
    public Guid FlagId { get; set; }
    public Guid EvaluationId { get; set; }
    public Guid TenantId { get; set; }
    public Guid CompanyId { get; set; }
    public Guid MembershipId { get; set; }
    public DateOnly PeriodDate { get; set; }
    public EngagementClassification Classification { get; set; }
    public decimal? Probability { get; set; }
    /// <summary>Current and previous thirty-day counts, days to term end and renewal state (JSON).</summary>
    public string FeaturesJson { get; set; } = "{}";
    /// <summary>Reasons in display order (JSON array of code/effect/text).</summary>
    public string ReasonsJson { get; set; } = "[]";
    public DateTimeOffset EvaluatedAt { get; set; }
    public DateTimeOffset? AlertedAt { get; set; }
}
