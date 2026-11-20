using BizConnect.B2BNetworking.Application.Features.Insights;
using BizConnect.B2BNetworking.Application.Features.Insights.Queries.GetInsightEvidence;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Insights.Queries.GetInsightEvidence;

public sealed class GetInsightEvidenceQueryHandlerTests
{
    private sealed class Reader : IInsightsReader
    {
        public (Guid? Tenant, string Channel, Guid? After, int Size)? Asked;
        public Task<IReadOnlyList<InsightMetric>> SnapshotAsync(Guid? tenant, DateTimeOffset start, DateTimeOffset end, CancellationToken ct) => throw new NotSupportedException();
        public Task<InsightEvidencePage> EvidenceAsync(Guid? tenant, string channel, Guid? after, int size, CancellationToken ct)
        {
            Asked = (tenant, channel, after, size);
            return Task.FromResult(new InsightEvidencePage([new(Guid.NewGuid(), "b2b-networking-service", "ConnectionChanged", 1, tenant, "NETWORKING",
                "Connection_ACCEPTED", "Connection", Guid.NewGuid(), "SUCCESS", null, null, TestData.T0)], null));
        }
    }

    [Fact]
    public async Task ReadsNextEvidencePageOfChannel()
    {
        var reader = new Reader();
        var (tenant, after) = (Guid.NewGuid(), Guid.NewGuid());

        var page = await new GetInsightEvidenceQueryHandler(reader).Handle(new(tenant, "connection-history", after, 50), default);

        Assert.Equal("Connection_ACCEPTED", Assert.Single(page.Items).Action);
        Assert.Equal((tenant, "connection-history", after, 50), reader.Asked);
    }
}
