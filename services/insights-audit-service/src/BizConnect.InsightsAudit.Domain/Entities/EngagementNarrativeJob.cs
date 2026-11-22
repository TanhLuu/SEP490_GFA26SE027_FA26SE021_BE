using BizConnect.InsightsAudit.Domain.Enums;

namespace BizConnect.InsightsAudit.Domain.Entities;

public sealed class EngagementNarrativeJob
{
    public Guid JobId { get; set; }
    public Guid TenantId { get; set; }
    public Guid CompanyId { get; set; }
    public Guid RequestedByAccountId { get; set; }
    public Guid ClientRequestId { get; set; }
    public EngagementJobStatus Status { get; set; } = EngagementJobStatus.QUEUED;
    public DateTimeOffset RequestedAt { get; set; }
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public DateTimeOffset? LeaseUntil { get; set; }
    public Guid? LeaseToken { get; set; }
    public int Attempts { get; set; }
    public string? PreparedSummaryJson { get; set; }
    public string? SubjectVersion { get; set; }
    public string? ExpectedLevel { get; set; }
    public Guid? AnalysisId { get; set; }
    public string? EngagementLevel { get; set; }
    public string? RationaleText { get; set; }
    public string? AssessmentJson { get; set; }
    public bool? Duplicate { get; set; }
    /// <summary>AI-authored result. Historical RULES values are retained only for audit.</summary>
    public RationaleSource? RationaleSource { get; set; }
    public string? ErrorCode { get; set; }
}
