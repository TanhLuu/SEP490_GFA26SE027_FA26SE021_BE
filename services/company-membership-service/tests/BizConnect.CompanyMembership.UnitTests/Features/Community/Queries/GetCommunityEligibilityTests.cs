using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Community.Queries.GetCommunityEligibility;

namespace BizConnect.CompanyMembership.UnitTests.Features.Community.Queries;

// FN-030-06 Read community eligibility and engagement projections
public sealed class GetCommunityEligibilityTests
{
    private readonly FakeCompanyStore _store=new();
    private Membership Seed(MembershipStatus status=MembershipStatus.ACTIVE)
    {
        _store.Seed(TestData.Company());
        return _store.Seed(new Membership { MembershipId=Guid.NewGuid(),CompanyId=TestData.CompanyId,TenantId=TestData.TenantId,Status=status,CreatedAt=TestData.Now.AddDays(-30),UpdatedAt=TestData.Now,Version=2 });
    }

    [Fact, UnitCase("FN-030-06", "UTCID03", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN030_06_UTCID03_ReturnsTenantScopedEligibleMemberships()
    {
        var member = Seed();

        var result = await new GetCommunityEligibilityQueryHandler(new FakeProjections(_store)).Handle(new(TestData.TenantId, new()), default);

        Assert.True(result.CriteriaValid);
        Assert.Equal(member.MembershipId, Assert.Single(result.MembershipIds));
    }
}
