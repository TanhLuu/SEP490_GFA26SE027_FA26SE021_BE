using BizConnect.B2BNetworking.Application.Features.Insights;
using BizConnect.B2BNetworking.Application.Features.Insights.Queries.GetInsightSnapshot;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Insights.Queries.GetInsightSnapshot;

public sealed class GetInsightSnapshotQueryHandlerTests
{
    private sealed class Reader : IInsightsReader
    {
        public (Guid? Tenant, DateTimeOffset Start, DateTimeOffset End)? Asked;
        public Task<IReadOnlyList<InsightMetric>> SnapshotAsync(Guid? tenant, DateTimeOffset start, DateTimeOffset end, CancellationToken ct)
        {
            Asked = (tenant, start, end);
            return Task.FromResult<IReadOnlyList<InsightMetric>>([new("b2b-networking-service", "CONNECTIONS_CREATED", tenant, "NONE", null, null, 4, start, end, end)]);
        }
        public Task<InsightEvidencePage> EvidenceAsync(Guid? tenant, string channel, Guid? after, int size, CancellationToken ct) => throw new NotSupportedException();
    }

    [Fact]
    public async Task ReturnsDailyMetricsOfAssociation()
    {
        var reader = new Reader();
        var tenant = Guid.NewGuid();

        var metrics = await new GetInsightSnapshotQueryHandler(reader).Handle(new(tenant, TestData.T0, TestData.T0.AddDays(1)), default);

        Assert.Equal(4, Assert.Single(metrics).Value);
        Assert.Equal((tenant, TestData.T0, TestData.T0.AddDays(1)), reader.Asked);
    }
}
