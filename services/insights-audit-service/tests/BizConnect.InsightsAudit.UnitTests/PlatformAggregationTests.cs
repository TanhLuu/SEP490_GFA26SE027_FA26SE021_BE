using BizConnect.InsightsAudit.Application;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests;

public sealed class PlatformAggregationTests
{
    [Fact]
    public void UsesLatestGaugePerTenantAndIgnoresTierBreakdowns()
    {
        var a = Guid.NewGuid(); var b = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        MetricRow Row(decimal value, DateTimeOffset captured, string dimension = "NONE") =>
            new("MEMBERSHIP_ACTIVE", "COUNT", "CURRENT_STATE_AT_CAPTURE", dimension, null, null,
                value, now.AddDays(-1), now, captured);
        var rows = PlatformAggregation.Sum([
            new(a, Row(2, now.AddHours(-3))), new(a, Row(5, now.AddHours(-1))),
            new(a, Row(5, now, "TIER")), new(b, Row(7, now.AddHours(-2)))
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
}
