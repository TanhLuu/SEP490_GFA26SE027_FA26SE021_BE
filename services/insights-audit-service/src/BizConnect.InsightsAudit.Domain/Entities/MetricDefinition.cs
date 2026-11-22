using BizConnect.InsightsAudit.Domain.Enums;

namespace BizConnect.InsightsAudit.Domain.Entities;

public sealed class MetricDefinition
{
    public Guid MetricDefinitionId { get; set; }
    public string Code { get; set; } = "";
    public string Unit { get; set; } = "";
    public string? Description { get; set; }
}
