using BizConnect.CompanyMembership.Application.Features.Insights;
using BizConnect.CompanyMembership.Application.Features.Insights.Queries.ReadInsightSnapshot;
using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests.Features.Insights.Queries.ReadInsightSnapshot;

public sealed class ReadInsightSnapshotQueryHandlerTests
{
    private readonly FakeCompanyStore _store = new();

    private Task<IReadOnlyList<InsightMetric>> Handle(Guid? tenant, DateTimeOffset start, DateTimeOffset end) =>
        new ReadInsightSnapshotQueryHandler(new FakeInsights(_store)).Handle(new(tenant, start, end), default);

    [Fact]
    public async Task ReturnsSnapshotMetricsForDay()
    {
        var start = BizConnect.Time.VietnamTime.DayStart(TestData.Now);
        var end = start.AddDays(1);
        var result = await Handle(TestData.TenantId, start, end);

        Assert.NotNull(result);
    }

    [Fact]
    public async Task InvalidDayThrows()
    {
        var start = BizConnect.Time.VietnamTime.DayStart(TestData.Now);
        var end = start.AddDays(1);
        await Assert.ThrowsAsync<ArgumentException>(() => Handle(TestData.TenantId, start.AddHours(1), end));
    }

    [Fact]
    public async Task MissingTenantThrows()
    {
        var start = BizConnect.Time.VietnamTime.DayStart(TestData.Now);
        var end = start.AddDays(1);
        await Assert.ThrowsAsync<ArgumentException>(() => Handle(null, start, end));
    }
}
