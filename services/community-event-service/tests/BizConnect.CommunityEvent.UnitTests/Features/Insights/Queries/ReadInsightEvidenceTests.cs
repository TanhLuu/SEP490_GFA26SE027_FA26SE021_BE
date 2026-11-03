using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Features.Insights;
using BizConnect.CommunityEvent.Application.Features.Insights.Queries.ReadInsightEvidence;

namespace BizConnect.CommunityEvent.UnitTests.Features.Insights.Queries;

// FN-049-04 Maintain lifecycle and read engagement evidence
public sealed class ReadInsightEvidenceTests
{

    [Fact, UnitCase("FN-049-04", "UTCID02", "N", Pre = "Valid stored state", Input = "ReadInsightEvidence: returns Bounded Page With Owner Cursor",
        Return = "Returns Bounded Page With Owner Cursor", Exception = "None")]
    public async Task FN049_04_UTCID02_ReturnsBoundedPageWithOwnerCursor()
    {
        var store = new InsightStore();
        var first = new InsightEvidenceSource(Guid.NewGuid(), Guid.NewGuid(), TestData.Now, TestData.Account);
        store.Evidence.AddRange([first, new(Guid.NewGuid(), Guid.NewGuid(), TestData.Now, null)]);
        var h = new ReadInsightEvidenceQueryHandler(store);

        var result = await h.Handle(new(TestData.Tenant, "event-created", null, 1), default);
        var replay = await h.Handle(new(TestData.Tenant, "event-created", null, 1), default);

        Assert.Equal(first.Source, result.Next);
        Assert.Equal(first.ResourceId, Assert.Single(result.Items).ResourceId);
        Assert.Equal(result.Items[0].EventId, replay.Items[0].EventId);
        Assert.Equal(2, store.RequestedTake);
    }

    [Fact, UnitCase("FN-049-04", "UTCID03", "A", Pre = "Valid stored state", Input = "ReadInsightEvidence: rejects Unscoped Evidence",
        Return = "No result; mutation is rejected", Exception = "ArgumentException")]
    public async Task FN049_04_UTCID03_RejectsUnscopedEvidence()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => new ReadInsightEvidenceQueryHandler(new InsightStore()).Handle(new(null, "attendance", null, 10), default));
    }
}
