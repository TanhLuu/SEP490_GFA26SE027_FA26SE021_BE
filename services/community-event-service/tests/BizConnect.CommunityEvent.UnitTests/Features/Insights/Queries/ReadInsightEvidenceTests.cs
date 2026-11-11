using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Features.Insights;
using BizConnect.CommunityEvent.Application.Features.Insights.Queries.ReadInsightEvidence;

namespace BizConnect.CommunityEvent.UnitTests.Features.Insights.Queries;

// FN-058-01 View member participation status
public sealed class ReadInsightEvidenceTests
{

    [Fact, UnitCase("FN-058-01", "UTCID02", "A", Pre = "Insights evidence request", Input = "Request evidence with neither company nor membership scope",
        Return = "No evidence returned", Exception = "ArgumentException (scope required)")]
    public async Task FN058_01_UTCID02_RejectsUnscopedEvidence()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => new ReadInsightEvidenceQueryHandler(new InsightStore()).Handle(new(null, "attendance", null, 10), default));
    }
}
