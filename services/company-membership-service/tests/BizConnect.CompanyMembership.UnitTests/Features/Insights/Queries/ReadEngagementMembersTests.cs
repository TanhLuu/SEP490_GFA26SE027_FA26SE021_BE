using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.Insights.Queries.ReadEngagementMembers;

namespace BizConnect.CompanyMembership.UnitTests.Features.Insights.Queries;

// FN-030-06 Read community eligibility and engagement projections
public sealed class ReadEngagementMembersTests
{
    private readonly FakeCompanyStore _store=new();

    [Fact, UnitCase("FN-030-06", "UTCID08", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN030_06_UTCID08_ReturnsPaidAssessmentMemberships()
    {
        TestData.ApprovedBusiness(_store);
        var member = TestData.Member(_store);

        var result = await new ReadEngagementMembersQueryHandler(new FakeInsights(_store)).Handle(new(TestData.TenantId, null, 10), default);

        Assert.Equal(member.MembershipId, Assert.Single(result.Items).MembershipId);
        Assert.Null(result.Next);
        Assert.Equal(0, _store.Saves);
    }
}
