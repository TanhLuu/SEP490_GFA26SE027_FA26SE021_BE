using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.Insights.Queries.ReadEngagementSignals;

namespace BizConnect.CompanyMembership.UnitTests.Features.Insights.Queries;

// FN-030-01 View member list, profile and history
public sealed class ReadEngagementSignalsTests
{
    private readonly FakeCompanyStore _store=new();
    private static DateTimeOffset Start => new(2026,11,2,17,0,0,TimeSpan.Zero);

    [Fact, UnitCase("FN-030-01", "UTCID06", "N", Pre = "Active member with a paid term", Input = "Read engagement signals for one day",
        Return = "Availability flags and one membership period from the paid term; renewal ACTIVE", Exception = "None")]
    public async Task FN030_01_UTCID06_UsesPaidTermHistoryForAvailability()
    {
        TestData.ApprovedBusiness(_store);
        var member = TestData.Member(_store);

        var result = await new ReadEngagementSignalsQueryHandler(new FakeInsights(_store)).Handle(new(TestData.TenantId, TestData.CompanyId, Start, Start.AddDays(1)), default);

        Assert.Equal(member.MembershipId, result.MembershipId);
        Assert.True(result.Availability!["EVENTS_ATTENDED"]);
        Assert.True(result.Availability["B2B_POSTS_PUBLISHED"]);
        Assert.Single(result.MembershipPeriods!);
        Assert.Equal("ACTIVE", result.Renewal!.Status);
        Assert.Empty(result.Signals);
    }
}
