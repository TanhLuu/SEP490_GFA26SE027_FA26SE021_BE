namespace BizConnect.InsightsAudit.Application.Features.Reports;

public sealed record OwnerMetric(string Producer, string Code, Guid TenantId, string DimensionType,
    Guid? DimensionId, string? DimensionLabel, decimal Value,
    DateTimeOffset PeriodStart, DateTimeOffset PeriodEnd, DateTimeOffset CapturedAt);

/// <summary>Daily metric snapshots that owner services publish. Member analysis finds the associations to evaluate from them.</summary>
public interface IReportStore
{
    Task CaptureAsync(OwnerMetric metric, CancellationToken ct);
}
