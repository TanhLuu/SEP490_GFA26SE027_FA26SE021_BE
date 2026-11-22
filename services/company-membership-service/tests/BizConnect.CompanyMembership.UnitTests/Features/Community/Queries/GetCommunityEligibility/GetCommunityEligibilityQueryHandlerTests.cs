using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Community.Queries.GetCommunityEligibility;

namespace BizConnect.CompanyMembership.UnitTests.Features.Community.Queries.GetCommunityEligibility;

public sealed class GetCommunityEligibilityQueryHandlerTests
{
    private readonly FakeCompanyStore _store=new();
    private Membership Seed(MembershipStatus status=MembershipStatus.ACTIVE)
    {
        _store.Seed(TestData.Company());
        return _store.Seed(new Membership { MembershipId=Guid.NewGuid(),CompanyId=TestData.CompanyId,TenantId=TestData.TenantId,Status=status,CreatedAt=TestData.Now.AddDays(-30),UpdatedAt=TestData.Now,Version=2 });
    }

    [Fact]
    public async Task ReturnsTenantScopedEligibleMemberships()
    {
        var member = Seed();

        var result = await new GetCommunityEligibilityQueryHandler(new FakeProjections(_store)).Handle(new(TestData.TenantId, new()), default);

        Assert.True(result.CriteriaValid);
        Assert.Equal(member.MembershipId, Assert.Single(result.MembershipIds));
    }
}
