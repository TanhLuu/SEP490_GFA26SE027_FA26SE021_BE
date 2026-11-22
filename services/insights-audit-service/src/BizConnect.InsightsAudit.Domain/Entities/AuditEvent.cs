using BizConnect.InsightsAudit.Domain.Enums;

namespace BizConnect.InsightsAudit.Domain.Entities;

public sealed class AuditEvent
{
    public Guid AuditEventId { get; set; }
    public Guid? TenantId { get; set; }
    public AuditCategory Category { get; set; }
    public string Action { get; set; } = "";
    public AuditActorType ActorType { get; set; }
    public Guid? ActorId { get; set; }
    public string ResourceType { get; set; } = "";
    public Guid? ResourceId { get; set; }
    public string Result { get; set; } = "";
    public string? IpAddress { get; set; }
    public Guid? CorrelationId { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
    public DateTimeOffset IngestedAt { get; set; }
}
