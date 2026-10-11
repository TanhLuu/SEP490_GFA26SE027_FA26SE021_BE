namespace BizConnect.InsightsAudit.Application;

public sealed record TenantMetric(Guid TenantId, MetricRow Metric);

public static class PlatformAggregation
{
    // Only source totals, never both totals and their tier/industry breakdowns.
    public static IReadOnlyList<MetricRow> Sum(IReadOnlyList<TenantMetric> source, PeriodFilter period)
    {
        return source.Where(x => x.Metric.DimensionType == "NONE")
            .GroupBy(x => new { x.TenantId, x.Metric.Code })
            .Select(g => {
                var latest = g.OrderByDescending(x => x.Metric.CapturedAt).First().Metric;
                return latest with { Value = latest.Semantics == "CURRENT_STATE_AT_CAPTURE"
                    ? latest.Value : g.Sum(x => x.Metric.Value) };
            })
            .GroupBy(x => x.Code)
            .Select(g => {
                var first = g.First();
                return first with {
                    Value = g.Sum(x => x.Value), Start = period.Start, End = period.End,
                    // Oldest contributor, so a fresh tenant cannot hide stale contributors.
                    CapturedAt = g.Min(x => x.CapturedAt),
                    DimensionType = "OTHER", DimensionId = BizConnect.InsightsAudit.Domain.ReportingRules.StableId("aggregate:" + first.Code),
                    DimensionLabel = $"Tổng từ {g.Count()} hiệp hội có số liệu"
                };
            }).OrderBy(x => x.Code).ToArray();
    }
}
