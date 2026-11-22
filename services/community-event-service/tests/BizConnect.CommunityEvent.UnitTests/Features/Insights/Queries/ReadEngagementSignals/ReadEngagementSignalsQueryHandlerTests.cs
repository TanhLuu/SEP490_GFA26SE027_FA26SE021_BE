using BizConnect.CommunityEvent.Application.Features.Insights.Queries.ReadEngagementSignals;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Insights.Queries.ReadEngagementSignals;

public sealed class ReadEngagementSignalsQueryHandlerTests
{


    [Fact]
    public async Task MapsDistinctParticipationAndOpportunityTotals()
    {
        var store = new InsightStore();

        var result = await new ReadEngagementSignalsQueryHandler(store).Handle(new(TestData.Tenant, TestData.Company, TestData.Now.AddDays(-30), TestData.Now, TestData.Membership), default);

        Assert.Equal(2, result.Signals["EVENTS_ATTENDED"]);
        Assert.Equal(4, result.Signals["COMMUNITY_PARTICIPATIONS"]);
        Assert.Equal(8, result.OpportunityCounts!["COMMUNITY_PARTICIPATIONS"]);
        Assert.True(result.Availability!["EVENTS_ATTENDED"]);
        Assert.Equal(TestData.Membership, result.MembershipId);
    }
}
