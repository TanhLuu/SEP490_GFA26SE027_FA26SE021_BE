using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Features.Insights.Queries.ReadEngagementSignals;

namespace BizConnect.CommunityEvent.UnitTests.Features.Insights.Queries;

// FN-058-01 View member participation status
public sealed class ReadEngagementSignalsTests
{

    [Fact, UnitCase("FN-058-01", "UTCID01", "N", Pre = "Company attended events and joined community activities in the last 30 days", Input = "Read engagement signals for the membership",
        Return = "EVENTS_ATTENDED 2, COMMUNITY_PARTICIPATIONS 4 of 8 opportunities; availability flags set", Exception = "None")]
    public async Task FN058_01_UTCID01_MapsDistinctParticipationAndOpportunityTotals()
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
