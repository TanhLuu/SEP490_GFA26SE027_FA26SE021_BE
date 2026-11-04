using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Features.Insights.Queries.ReadInsightSnapshot;

namespace BizConnect.CommunityEvent.UnitTests.Features.Insights.Queries;

// FN-049-04 Maintain lifecycle and read engagement evidence
public sealed class ReadInsightSnapshotTests
{

    [Fact, UnitCase("FN-049-04", "UTCID04", "N", Pre = "Valid stored state", Input = "ReadInsightSnapshot: combines Daily And Current Metrics",
        Return = "Combines Daily And Current Metrics", Exception = "None")]
    public async Task FN049_04_UTCID04_CombinesDailyAndCurrentMetrics()
    {
        var store = new InsightStore();
        var start = new DateTimeOffset(2026, 11, 2, 17, 0, 0, TimeSpan.Zero);

        var result = await new ReadInsightSnapshotQueryHandler(store).Handle(new(TestData.Tenant, start, start.AddDays(1)), default);

        Assert.Equal(6, result.Count);
        Assert.Equal(6, result.Single(m => m.Code == "CONTENT_PUBLISHED").Value);
        Assert.All(result, m => Assert.Equal(TestData.Now, m.CapturedAt));
    }

    [Fact, UnitCase("FN-049-04", "UTCID05", "N", Pre = "Valid stored state", Input = "ReadInsightSnapshot: excludes Current Totals From Historical Day",
        Return = "Excludes Current Totals From Historical Day", Exception = "None")]
    public async Task FN049_04_UTCID05_ExcludesCurrentTotalsFromHistoricalDay()
    {
        var store = new InsightStore();
        var start = new DateTimeOffset(2026, 11, 1, 17, 0, 0, TimeSpan.Zero);

        var result = await new ReadInsightSnapshotQueryHandler(store).Handle(new(TestData.Tenant, start, start.AddDays(1)), default);

        Assert.Equal(3, result.Count);
        Assert.DoesNotContain("total", store.Reads);
    }

    [Fact, UnitCase("FN-049-04", "UTCID06", "B", Pre = "Valid stored state", Input = "ReadInsightSnapshot: rejects Non Vietnam Day Boundary",
        Return = "No result; mutation is rejected", Exception = "ArgumentException")]
    public async Task FN049_04_UTCID06_RejectsNonVietnamDayBoundary()
    {
        var store = new InsightStore();

        await Assert.ThrowsAsync<ArgumentException>(() => new ReadInsightSnapshotQueryHandler(store).Handle(new(TestData.Tenant, TestData.Now, TestData.Now.AddDays(1)), default));
        Assert.Empty(store.Reads);
    }
}
