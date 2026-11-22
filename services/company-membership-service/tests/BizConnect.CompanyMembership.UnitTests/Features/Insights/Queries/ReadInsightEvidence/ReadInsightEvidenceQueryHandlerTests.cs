using BizConnect.CompanyMembership.Application.Features.Insights;
using BizConnect.CompanyMembership.Application.Features.Insights.Queries.ReadInsightEvidence;
using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests.Features.Insights.Queries.ReadInsightEvidence;

public sealed class ReadInsightEvidenceQueryHandlerTests
{
    private readonly FakeCompanyStore _store = new();

    private Task<InsightEvidencePage> Handle(Guid tenant, string channel, Guid after, int size) =>
        new ReadInsightEvidenceQueryHandler(new FakeInsights(_store)).Handle(new(tenant, channel, after, size), default);

    [Fact]
    public async Task ReturnsEvidencePage()
    {
        var result = await Handle(TestData.TenantId, "admin-history", Guid.NewGuid(), 10);

        Assert.NotNull(result);
    }

    [Fact]
    public async Task InvalidSizeThrows()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => Handle(TestData.TenantId, "admin-history", Guid.NewGuid(), 0));
        await Assert.ThrowsAsync<ArgumentException>(() => Handle(TestData.TenantId, "admin-history", Guid.NewGuid(), 101));
    }
}
