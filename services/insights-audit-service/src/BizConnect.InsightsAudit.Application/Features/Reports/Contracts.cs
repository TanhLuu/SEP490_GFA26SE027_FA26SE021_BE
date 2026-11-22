using BizConnect.InsightsAudit.Domain.Enums;

namespace BizConnect.InsightsAudit.Application.Features.Reports;

public sealed record PeriodFilter(DateTimeOffset Start, DateTimeOffset End);
public sealed record MetricRow(string Code, string Unit, string Semantics, MetricDimensionType DimensionType,
    Guid? DimensionId, string? DimensionLabel, decimal Value,
    DateTimeOffset Start, DateTimeOffset End, DateTimeOffset CapturedAt);
public sealed record ReportResult(string Code, Guid TenantId, PeriodFilter Period,
    IReadOnlyList<MetricRow> Current, IReadOnlyList<MetricRow> Previous, string Availability);
public sealed record OwnerMetric(string Producer, string Code, Guid TenantId, string DimensionType,
    Guid? DimensionId, string? DimensionLabel, decimal Value,
    DateTimeOffset PeriodStart, DateTimeOffset PeriodEnd, DateTimeOffset CapturedAt);

/// <summary>Metric snapshots that owner services publish, read back as association reports.</summary>
public interface IReportStore
{
    Task<ReportResult> ReportAsync(Guid tenant, string code, PeriodFilter period, CancellationToken ct);
    Task CaptureAsync(OwnerMetric metric, CancellationToken ct);
}
