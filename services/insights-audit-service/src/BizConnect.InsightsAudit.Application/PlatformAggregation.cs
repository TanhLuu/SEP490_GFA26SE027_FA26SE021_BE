namespace BizConnect.InsightsAudit.Application;

public sealed record TenantMetric(Guid TenantId, MetricRow Metric);

public static class PlatformAggregation
{
    private static IReadOnlyList<MetricRow> Totals(IEnumerable<MetricRow> source)
    {
        return source.Where(x => x.DimensionType == "NONE").GroupBy(x => x.Code)
            .Select(g => {
                var latest = g.OrderByDescending(x => x.CapturedAt).First();
                // A daily flow can be captured again; count each source window only once.
                var windows = g.GroupBy(x => new { x.Start, x.End })
                    .Select(w => w.OrderByDescending(x => x.CapturedAt).First());
                return latest.Semantics == "CURRENT_STATE_AT_CAPTURE" ? latest
                    : latest with { Value = windows.Sum(x => x.Value) };
            }).OrderBy(x => x.Code).ToArray();
    }

    public static IReadOnlyList<TenantReportBreakdown> Breakdown(IReadOnlyList<TenantMetric> source)
        => source.Where(x => x.Metric.DimensionType == "NONE").GroupBy(x => x.TenantId)
            .OrderBy(g => g.Key).Select(g => new TenantReportBreakdown(g.Key, Totals(g.Select(x => x.Metric))))
            .ToArray();

    // Observed source windows only: never fill gaps with zeros or carry stale gauges forward.
    public static IReadOnlyList<MetricTrendPoint> Trend(IReadOnlyList<TenantMetric> source, bool global = false)
        => source.Where(x => x.Metric.DimensionType == "NONE")
            .GroupBy(x => new { x.TenantId, x.Metric.Code, x.Metric.Start, x.Metric.End })
            .Select(g => g.OrderByDescending(x => x.Metric.CapturedAt).First())
            .GroupBy(x => new { x.Metric.Code, x.Metric.Start, x.Metric.End })
            .Select(g => new MetricTrendPoint(g.Key.Code, g.First().Metric.Semantics,
                g.Key.Start, g.Key.End, g.Sum(x => x.Metric.Value), g.Min(x => x.Metric.CapturedAt),
                global ? 0 : g.Select(x => x.TenantId).Distinct().Count()))
            .OrderBy(x => x.Code).ThenBy(x => x.Start).ToArray();

    // Only source totals, never both totals and their package/industry breakdowns.
    public static IReadOnlyList<MetricRow> Sum(IReadOnlyList<TenantMetric> source, PeriodFilter period)
    {
        return Breakdown(source).SelectMany(x => x.Metrics)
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
