using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Community.Queries.ValidateCommunityTargets;

namespace BizConnect.CompanyMembership.UnitTests.Features.Community.Queries.ValidateCommunityTargets;

public sealed class ValidateCommunityTargetsQueryHandlerTests
{
    private readonly FakeCompanyStore _store=new();
    private Membership Seed(MembershipStatus status=MembershipStatus.ACTIVE)
    {
        _store.Seed(TestData.Company());
        return _store.Seed(new Membership { MembershipId=Guid.NewGuid(),CompanyId=TestData.CompanyId,TenantId=TestData.TenantId,Status=status,CreatedAt=TestData.Now.AddDays(-30),UpdatedAt=TestData.Now,Version=2 });
    }

    [Fact]
    public async Task ValidatesCompanyOnlyInItsAssociation()
    {
        Seed();

        var result = await new ValidateCommunityTargetsQueryHandler(new FakeProjections(_store)).Handle(new(TestData.TenantId, [new("COMPANY", TestData.CompanyId)]), default);

        Assert.True(Assert.Single(result.Targets).IsValid);
        Assert.Equal(TestData.TenantId, result.TenantId);
    }

}
