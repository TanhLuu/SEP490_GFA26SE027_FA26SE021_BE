using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Community.Queries.GetCommunityEligibility;

namespace BizConnect.CompanyMembership.UnitTests.Features.Community.Queries;

// FN-030-01 View member list, profile and history
public sealed class GetCommunityEligibilityTests
{
    private readonly FakeCompanyStore _store=new();
    private Membership Seed(MembershipStatus status=MembershipStatus.ACTIVE)
    {
        _store.Seed(TestData.Company());
        return _store.Seed(new Membership { MembershipId=Guid.NewGuid(),CompanyId=TestData.CompanyId,TenantId=TestData.TenantId,Status=status,CreatedAt=TestData.Now.AddDays(-30),UpdatedAt=TestData.Now,Version=2 });
    }

    [Fact, UnitCase("FN-030-01", "UTCID03", "N", Pre = "One active member in the association", Input = "Read members eligible for a community audience",
        Return = "Criteria valid; that membership returned", Exception = "None")]
    public async Task FN030_01_UTCID03_ReturnsTenantScopedEligibleMemberships()
    {
        var member = Seed();

        var result = await new GetCommunityEligibilityQueryHandler(new FakeProjections(_store)).Handle(new(TestData.TenantId, new()), default);

        Assert.True(result.CriteriaValid);
        Assert.Equal(member.MembershipId, Assert.Single(result.MembershipIds));
    }
}
