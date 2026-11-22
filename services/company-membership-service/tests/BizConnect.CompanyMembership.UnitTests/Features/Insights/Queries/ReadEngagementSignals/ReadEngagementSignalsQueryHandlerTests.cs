using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.Insights.Queries.ReadEngagementSignals;

namespace BizConnect.CompanyMembership.UnitTests.Features.Insights.Queries.ReadEngagementSignals;

public sealed class ReadEngagementSignalsQueryHandlerTests
{
    private readonly FakeCompanyStore _store=new();
    private static DateTimeOffset Start => new(2026,11,2,17,0,0,TimeSpan.Zero);

    [Fact]
    public async Task UsesPaidTermHistoryForAvailability()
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
