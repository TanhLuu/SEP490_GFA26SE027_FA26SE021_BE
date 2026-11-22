using BizConnect.CommunityEvent.Application.Features.Insights.Queries.ReadInsightEvidence;
using BizConnect.CommunityEvent.Application.Features.Insights;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Insights.Queries.ReadInsightEvidence;

public sealed class ReadInsightEvidenceQueryHandlerTests
{


    [Fact]
    public async Task RejectsUnscopedEvidence()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => new ReadInsightEvidenceQueryHandler(new InsightStore()).Handle(new(null, "attendance", null, 10), default));
    }
}
