using BizConnect.InsightsAudit.Domain.Enums;

namespace BizConnect.InsightsAudit.Domain.Entities;

public sealed class ReportExportJob
{
    public Guid ReportExportJobId { get; set; }
    public Guid TenantId { get; set; }
    public Guid RequestedByAccountId { get; set; }
    public string ReportCode { get; set; } = "";
    public string FilterJson { get; set; } = "";
    public string Format { get; set; } = "";
    public ExportJobStatus Status { get; set; }
    public string? ObjectKey { get; set; }
    public string? ChecksumSha256 { get; set; }
    public DateTimeOffset RequestedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public DateTimeOffset? ExpiresAt { get; set; }
}
