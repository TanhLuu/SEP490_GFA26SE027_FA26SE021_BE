using BizConnect.InsightsAudit.Domain.Enums;

namespace BizConnect.InsightsAudit.Domain.Entities;

public sealed class EngagementRiskProjection
{
    public Guid EngagementRiskProjectionId { get; set; }
    public Guid TenantId { get; set; }
    public Guid CompanyId { get; set; }
    public Guid? MembershipId { get; set; }
    public DateTimeOffset SourceCalculatedAt { get; set; }
    public string? ContextJson { get; set; }
}
