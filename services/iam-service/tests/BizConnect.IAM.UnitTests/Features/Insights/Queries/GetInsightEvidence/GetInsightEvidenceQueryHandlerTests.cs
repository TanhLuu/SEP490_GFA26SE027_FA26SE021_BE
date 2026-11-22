using BizConnect.IAM.Application.Features.Insights;
using BizConnect.IAM.Application.Features.Insights.Queries.GetInsightEvidence;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Insights.Queries.GetInsightEvidence;

public sealed class GetInsightEvidenceQueryHandlerTests
{
    private sealed class Evidence : IInsightsReader
    {
        public (Guid? Tenant, string Channel, Guid? After, int Size)? Asked { get; private set; }
        public Task<InsightEvidencePage> EvidenceAsync(Guid? tenant, string channel, Guid? after, int size, CancellationToken ct)
        {
            Asked = (tenant, channel, after, size);
            return Task.FromResult(new InsightEvidencePage([], null));
        }
    }

    [Fact]
    public async Task ReadsRequestedPageOfChannel()
    {
        var reader = new Evidence();
        var tenant = Guid.NewGuid();
        var after = Guid.NewGuid();

        var page = await new GetInsightEvidenceQueryHandler(reader).Handle(new(tenant, "admin-history", after, 50), default);

        Assert.Equal((tenant, "admin-history", after, 50), reader.Asked!.Value);
        Assert.Empty(page.Items);
    }
}
