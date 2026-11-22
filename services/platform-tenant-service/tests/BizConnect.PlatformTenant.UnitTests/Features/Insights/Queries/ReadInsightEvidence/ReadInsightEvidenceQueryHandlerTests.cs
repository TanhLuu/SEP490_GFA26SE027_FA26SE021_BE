using System;
using BizConnect.PlatformTenant.Application.Features.Insights;
using BizConnect.PlatformTenant.Application.Features.Insights.Queries.ReadInsightEvidence;
using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.Insights.Queries.ReadInsightEvidence;

public sealed class ReadInsightEvidenceQueryHandlerTests
{
    private readonly FakeTenantStore _store = new();

    private Task<InsightEvidencePage> Read(ReadInsightEvidenceQuery request, CancellationToken ct = default) =>
        new ReadInsightEvidenceQueryHandler(_store).Handle(request, ct);

    [Fact]
    public async Task ReturnsTenantHistoryEvidence()
    {
        var res = await Read(new(TestData.TenantId, "tenant-history", Guid.NewGuid(), 10));
        Assert.NotNull(res);
    }

    [Fact]
    public async Task InvalidChannelThrows()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => Read(new(TestData.TenantId, "invalid-channel", Guid.NewGuid(), 10)));
    }
}
