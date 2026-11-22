using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Community.Queries.GetCommunityMembership;

namespace BizConnect.CompanyMembership.UnitTests.Features.Community.Queries.GetCommunityMembership;

public sealed class GetCommunityMembershipQueryHandlerTests
{
    private readonly FakeCompanyStore _store=new();
    private Membership Seed(MembershipStatus status=MembershipStatus.ACTIVE)
    {
        _store.Seed(TestData.Company());
        return _store.Seed(new Membership { MembershipId=Guid.NewGuid(),CompanyId=TestData.CompanyId,TenantId=TestData.TenantId,Status=status,CreatedAt=TestData.Now.AddDays(-30),UpdatedAt=TestData.Now,Version=2 });
    }

    [Fact]
    public async Task ReturnsActiveMembershipContext()
    {
        var member = Seed();

        var result = await new GetCommunityMembershipQueryHandler(new FakeProjections(_store)).Handle(new(TestData.TenantId, TestData.CompanyId), default);

        Assert.Equal(member.MembershipId, result.MembershipId);
        Assert.True(result.ActiveMembership);
        Assert.True(result.CompanyUsable);
    }
}
