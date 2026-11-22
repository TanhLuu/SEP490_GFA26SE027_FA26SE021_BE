using BizConnect.InsightsAudit.Domain.Enums;

namespace BizConnect.InsightsAudit.Domain.Entities;

public sealed class AuditExportJob
{
    public Guid AuditExportJobId { get; set; }
    public Guid? TenantId { get; set; }
    public Guid RequestedByAccountId { get; set; }
    public string FilterJson { get; set; } = "";
    public ExportJobStatus Status { get; set; }
    public string? ObjectKey { get; set; }
    public DateTimeOffset RequestedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public DateTimeOffset? ExpiresAt { get; set; }
}
