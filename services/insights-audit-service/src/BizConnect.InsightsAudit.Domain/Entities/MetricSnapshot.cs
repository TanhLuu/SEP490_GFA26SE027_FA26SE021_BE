using BizConnect.InsightsAudit.Domain.Enums;

namespace BizConnect.InsightsAudit.Domain.Entities;

public sealed class MetricSnapshot
{
    public Guid MetricSnapshotId { get; set; }
    public Guid MetricDefinitionId { get; set; }
    public Guid TenantId { get; set; }
    public MetricDimensionType DimensionType { get; set; }
    public Guid? DimensionId { get; set; }
    public string? DimensionLabel { get; set; }
    public DateTimeOffset PeriodStart { get; set; }
    public DateTimeOffset PeriodEnd { get; set; }
    public decimal NumericValue { get; set; }
    public DateTimeOffset CapturedAt { get; set; }
}
