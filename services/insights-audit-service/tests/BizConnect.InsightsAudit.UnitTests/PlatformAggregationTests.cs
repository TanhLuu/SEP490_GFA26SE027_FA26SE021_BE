using BizConnect.InsightsAudit.Application;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests;

public sealed class PlatformAggregationTests
{
    [Fact]
    public void UsesLatestGaugePerTenantAndIgnoresPackageBreakdowns()
    {
        var a = Guid.NewGuid(); var b = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        MetricRow Row(decimal value, DateTimeOffset captured, string dimension = "NONE") =>
            new("MEMBERSHIP_ACTIVE", "COUNT", "CURRENT_STATE_AT_CAPTURE", dimension, null, null,
                value, now.AddDays(-1), now, captured);
        var rows = PlatformAggregation.Sum([
            new(a, Row(2, now.AddHours(-3))), new(a, Row(5, now.AddHours(-1))),
            new(a, Row(5, now, "PACKAGE")), new(b, Row(7, now.AddHours(-2)))
        ], new(now.AddDays(-2), now));
        var total = Assert.Single(rows);
        Assert.Equal(12, total.Value);
        Assert.Equal(now.AddHours(-2), total.CapturedAt);
        Assert.NotNull(total.DimensionId);
    }

    [Fact]
    public void AddsPeriodFlowsAcrossDaysAndTenantsWithoutInventingMissingMetrics()
    {
        var now = DateTimeOffset.UtcNow; var a = Guid.NewGuid(); var b = Guid.NewGuid();
        MetricRow Row(decimal value, int day) => new("EVENT_CREATED", "COUNT", "CREATED_IN_PERIOD",
            "NONE", null, null, value, now.AddDays(day), now.AddDays(day + 1), now);
        var total = Assert.Single(PlatformAggregation.Sum([
            new(a, Row(2, -2)), new(a, Row(3, -1)), new(b, Row(4, -1))
        ], new(now.AddDays(-2), now)));
        Assert.Equal(9, total.Value);
        Assert.Empty(PlatformAggregation.Sum([], new(now.AddDays(-2), now)));
    }

    [Fact]
    public void TenantBreakdownReconcilesWithTotalsAndDoesNotInventMissingMetrics()
    {
        var a = Guid.NewGuid(); var b = Guid.NewGuid(); var now = DateTimeOffset.UtcNow;
        MetricRow Row(string code, decimal value, int hours, string dimension = "NONE") =>
            new(code, "COUNT", "CURRENT_STATE_AT_CAPTURE", dimension, null, null,
                value, now.AddDays(-1), now, now.AddHours(hours));
        TenantMetric[] source = [new(a, Row("MEMBERSHIP_ACTIVE", 2, -3)),
            new(a, Row("MEMBERSHIP_ACTIVE", 5, -1)), new(a, Row("MEMBERSHIP_ACTIVE", 5, 0, "PACKAGE")),
            new(b, Row("MEMBERSHIP_ACTIVE", 7, -2)), new(a, Row("MEMBERSHIP_SUSPENDED", 1, -1))];
        var details = PlatformAggregation.Breakdown(source);
        Assert.Equal(2, details.Count);
        Assert.DoesNotContain(details.Single(x => x.TenantId == b).Metrics, x => x.Code == "MEMBERSHIP_SUSPENDED");
        foreach (var total in PlatformAggregation.Sum(source, new(now.AddDays(-2), now)))
            Assert.Equal(total.Value, details.SelectMany(x => x.Metrics).Where(x => x.Code == total.Code).Sum(x => x.Value));
    }

    [Fact]
    public void TrendUsesObservedWindowsAndExposesVaryingTenantCoverageWithoutDoubleCountingRecaptures()
    {
        var a = Guid.NewGuid(); var b = Guid.NewGuid(); var start = new DateTimeOffset(2026, 10, 1, 0, 0, 0, TimeSpan.Zero);
        TenantMetric Row(Guid tenant, decimal value, int day, int hour) => new(tenant,
            new("EVENT_CREATED", "COUNT", "CREATED_IN_PERIOD", "NONE", null, null,
                value, start.AddDays(day), start.AddDays(day + 1), start.AddDays(day + 1).AddHours(hour)));
        TenantMetric[] source = [Row(a, 2, 0, 1), Row(a, 3, 0, 2), Row(b, 4, 0, 1), Row(a, 5, 2, 1)];
        var trend = PlatformAggregation.Trend(source);
        Assert.Equal(2, trend.Count); // Day 2 is missing, not zero.
        Assert.Equal(7, trend[0].Value); Assert.Equal(2, trend[0].SourceTenantCount);
        Assert.Equal(5, trend[1].Value); Assert.Equal(1, trend[1].SourceTenantCount);
        Assert.Equal(12, Assert.Single(PlatformAggregation.Sum(source, new(start, start.AddDays(3)))).Value);
    }

    [Fact]
    public void GaugeTrendKeepsEachObservedDayWhilePeriodTotalUsesLatestState()
    {
        var a = Guid.NewGuid(); var start = new DateTimeOffset(2026, 10, 1, 0, 0, 0, TimeSpan.Zero);
        TenantMetric Row(decimal value, int day) => new(a,
            new("MEMBERSHIP_ACTIVE", "COUNT", "CURRENT_STATE_AT_CAPTURE", "NONE", null, null,
                value, start.AddDays(day), start.AddDays(day + 1), start.AddDays(day).AddHours(12)));
        TenantMetric[] source = [Row(5, 0), Row(7, 1)];
        Assert.Equal(new decimal[] { 5, 7 }, PlatformAggregation.Trend(source).Select(x => x.Value));
        Assert.Equal(7, Assert.Single(PlatformAggregation.Sum(source, new(start, start.AddDays(2)))).Value);
        Assert.All(PlatformAggregation.Trend(source, global: true), x => Assert.Equal(0, x.SourceTenantCount));
        Assert.Empty(PlatformAggregation.Breakdown([])); Assert.Empty(PlatformAggregation.Trend([]));
    }
}
