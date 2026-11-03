using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Features.Insights.Queries.ReadEngagementSignals;

namespace BizConnect.CommunityEvent.UnitTests.Features.Insights.Queries;

// FN-049-04 Maintain lifecycle and read engagement evidence
public sealed class ReadEngagementSignalsTests
{

    [Fact, UnitCase("FN-049-04", "UTCID01", "N", Pre = "Valid stored state", Input = "ReadEngagementSignals: maps Distinct Participation And Opportunity Totals",
        Return = "Maps Distinct Participation And Opportunity Totals", Exception = "None")]
    public async Task FN049_04_UTCID01_MapsDistinctParticipationAndOpportunityTotals()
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
