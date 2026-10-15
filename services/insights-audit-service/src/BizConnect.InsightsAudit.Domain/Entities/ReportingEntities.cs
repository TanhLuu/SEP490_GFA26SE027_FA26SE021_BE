namespace BizConnect.InsightsAudit.Domain.Entities;

public sealed class AuditEvent
{
    public Guid AuditEventId { get; set; }
    public Guid? TenantId { get; set; }
    public string Category { get; set; } = "";
    public string Action { get; set; } = "";
    public string ActorType { get; set; } = "";
    public Guid? ActorId { get; set; }
    public string ResourceType { get; set; } = "";
    public Guid? ResourceId { get; set; }
    public string Result { get; set; } = "";
    public string? IpAddress { get; set; }
    public Guid? CorrelationId { get; set; }
    public string? Metadata { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
    public DateTimeOffset IngestedAt { get; set; }
}

public sealed class MetricDefinition
{
    public Guid MetricDefinitionId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Domain { get; set; } = "";
    public string Unit { get; set; } = "";
    public string? Description { get; set; }
    public string Status { get; set; } = "";
}

public sealed class MetricSnapshot
{
    public Guid MetricSnapshotId { get; set; }
    public Guid MetricDefinitionId { get; set; }
    public Guid? TenantId { get; set; }
    public string DimensionType { get; set; } = "";
    public Guid? DimensionId { get; set; }
    public string? DimensionLabel { get; set; }
    public DateTimeOffset PeriodStart { get; set; }
    public DateTimeOffset PeriodEnd { get; set; }
    public decimal NumericValue { get; set; }
    public DateTimeOffset CapturedAt { get; set; }
}

public sealed class EngagementRiskProjection
{
    public Guid EngagementRiskProjectionId { get; set; }
    public Guid TenantId { get; set; }
    public Guid CompanyId { get; set; }
    public Guid? MembershipId { get; set; }
    public decimal? Score { get; set; }
    public decimal AvailablePoints { get; set; }
    public string RenewalStatus { get; set; } = "NONE";
    public DateTimeOffset? MembershipEndsAt { get; set; }
    public bool Renewed { get; set; }
    public string RiskLevel { get; set; } = "";
    public string? ExplanationSummary { get; set; }
    public DateTimeOffset SourceCalculatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    // Policy-scored analyses only: the policy revision, window and per-signal points behind the score.
    public string? PolicyVersion { get; set; }
    public int? WindowDays { get; set; }
    public string? ContributionsJson { get; set; }
    public DateTimeOffset? HighRiskNotifiedAt { get; set; }
}

public sealed class ReportExportJob
{
    public Guid ReportExportJobId { get; set; }
    public Guid? TenantId { get; set; }
    public Guid RequestedByAccountId { get; set; }
    public string ReportCode { get; set; } = "";
    public string FilterJson { get; set; } = "";
    public string Format { get; set; } = "";
    public string Status { get; set; } = "";
    public string? ObjectKey { get; set; }
    public string? ChecksumSha256 { get; set; }
    public DateTimeOffset RequestedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public DateTimeOffset? ExpiresAt { get; set; }
}

public sealed class AuditExportJob
{
    public Guid AuditExportJobId { get; set; }
    public Guid? TenantId { get; set; }
    public Guid RequestedByAccountId { get; set; }
    public string FilterJson { get; set; } = "";
    public string Status { get; set; } = "";
    public string? ObjectKey { get; set; }
    public DateTimeOffset RequestedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public DateTimeOffset? ExpiresAt { get; set; }
}

public sealed class InboxMessage
{
    public Guid EventId { get; set; }
    public string EventType { get; set; } = "";
    public string ProducerService { get; set; } = "";
    public string? AggregateType { get; set; }
    public Guid? AggregateId { get; set; }
    public int PayloadVersion { get; set; }
    public string Payload { get; set; } = "";
    public DateTimeOffset OccurredAt { get; set; }
    public DateTimeOffset ReceivedAt { get; set; }
    public DateTimeOffset? ProcessedAt { get; set; }
    public string Status { get; set; } = "";
    public int RetryCount { get; set; }
    public string? LastError { get; set; }
}

public sealed class OutboxMessage
{
    public Guid EventId { get; set; }
    public string EventType { get; set; } = "";
    public string? AggregateType { get; set; }
    public Guid? AggregateId { get; set; }
    public int PayloadVersion { get; set; }
    public string Payload { get; set; } = "";
    public DateTimeOffset OccurredAt { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
    public string Status { get; set; } = "";
    public int RetryCount { get; set; }
    public string? LastError { get; set; }
}
