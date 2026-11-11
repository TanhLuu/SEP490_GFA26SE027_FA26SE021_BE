using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Community.Queries.GetCommunityMembership;

namespace BizConnect.CompanyMembership.UnitTests.Features.Community.Queries;

// FN-030-01 View member list, profile and history
public sealed class GetCommunityMembershipTests
{
    private readonly FakeCompanyStore _store=new();
    private Membership Seed(MembershipStatus status=MembershipStatus.ACTIVE)
    {
        _store.Seed(TestData.Company());
        return _store.Seed(new Membership { MembershipId=Guid.NewGuid(),CompanyId=TestData.CompanyId,TenantId=TestData.TenantId,Status=status,CreatedAt=TestData.Now.AddDays(-30),UpdatedAt=TestData.Now,Version=2 });
    }

    [Fact, UnitCase("FN-030-01", "UTCID04", "N", Pre = "Active member company", Input = "Read the company's community membership context",
        Return = "Membership id returned; ActiveMembership and CompanyUsable true", Exception = "None")]
    public async Task FN030_01_UTCID04_ReturnsActiveMembershipContext()
    {
        var member = Seed();

        var result = await new GetCommunityMembershipQueryHandler(new FakeProjections(_store)).Handle(new(TestData.TenantId, TestData.CompanyId), default);

        Assert.Equal(member.MembershipId, result.MembershipId);
        Assert.True(result.ActiveMembership);
        Assert.True(result.CompanyUsable);
    }
}
