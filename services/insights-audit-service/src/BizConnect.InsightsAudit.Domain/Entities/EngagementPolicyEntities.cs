namespace BizConnect.InsightsAudit.Domain.Entities;

/// <summary>An engagement signal the owner services can measure. Names and direction are platform data;
/// Code must equal the measurement point reported by SourceService.</summary>
public sealed class EngagementSignalDefinition
{
    public Guid EngagementSignalDefinitionId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public string SourceService { get; set; } = "";
    public string Direction { get; set; } = "POSITIVE";
    public string Status { get; set; } = "ACTIVE";
    public int DisplayOrder { get; set; }
    public long Version { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>Scoring policy. TenantId null is the platform default; an association row overrides it entirely.</summary>
public sealed class EngagementRiskPolicy
{
    public Guid EngagementRiskPolicyId { get; set; }
    public Guid? TenantId { get; set; }
    public int WindowDays { get; set; }
    public decimal BaseScore { get; set; }
    public decimal LowThreshold { get; set; }
    public decimal MediumThreshold { get; set; }
    public int ExpiringWithinDays { get; set; }
    public bool AutoAnalysisEnabled { get; set; }
    public int AnalysisIntervalHours { get; set; }
    public bool NotifyOnHighRisk { get; set; }
    public long Version { get; set; }
    public Guid? UpdatedByAccountId { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public List<EngagementRiskPolicyWeight> Weights { get; set; } = [];
}

public sealed class EngagementRiskPolicyWeight
{
    public Guid EngagementRiskPolicyId { get; set; }
    public string SignalCode { get; set; } = "";
    public decimal Weight { get; set; }
    public decimal Cap { get; set; }
}
