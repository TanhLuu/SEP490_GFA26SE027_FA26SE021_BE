using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.Insights;
using BizConnect.PlatformTenant.Application.Features.Insights.Queries.ReadInsightEvidence;

namespace BizConnect.PlatformTenant.UnitTests.Features.Insights.Queries;

// FN-013-01 Look up associations and operational status
public sealed class ReadInsightEvidenceTests
{
    private readonly FakeTenantStore _store = new();

    private Task<InsightEvidencePage> Read(ReadInsightEvidenceQuery request, CancellationToken ct = default) =>
        new ReadInsightEvidenceQueryHandler(_store).Handle(request, ct);

    [Fact, UnitCase("FN-013-01", "UTCID01", "N", Pre = "Valid stored state", Input = "Tenant history channel, first page",
        Return = "Deterministic evidence ids and tenant scope", Exception = "None")]
    public async Task FN013_01_UTCID01_ReturnsStableEvidenceIdentity()
    {
        var result = await Read(new(TestData.TenantId, "tenant-history", null, 100));
        var source = _store.Row!.StatusHistory;

        Assert.Equal(source.Count, result.Items.Count);
        Assert.All(result.Items, item => Assert.Equal(TestData.TenantId, item.TenantId));
        Assert.Equal(source.Select(h => InsightsRules.EvidenceId("tenant-history", h.HistoryId, h.TenantId)).Order(), result.Items.Select(i => i.EventId).Order());
    }

    [Fact, UnitCase("FN-013-01", "UTCID02", "B", Pre = "Valid stored state", Input = "Page size 101",
        Return = "Store not queried", Exception = "ArgumentException")]
    public async Task FN013_01_UTCID02_RejectsUnboundedPage()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => Read(new(null, "tenant-history", null, 101)));
        Assert.Equal(0, _store.Reads);
    }
}
