using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Community.Queries.ValidateCommunityTargets;

namespace BizConnect.CompanyMembership.UnitTests.Features.Community.Queries;

// FN-030-01 View member list, profile and history
public sealed class ValidateCommunityTargetsTests
{
    private readonly FakeCompanyStore _store=new();
    private Membership Seed(MembershipStatus status=MembershipStatus.ACTIVE)
    {
        _store.Seed(TestData.Company());
        return _store.Seed(new Membership { MembershipId=Guid.NewGuid(),CompanyId=TestData.CompanyId,TenantId=TestData.TenantId,Status=status,CreatedAt=TestData.Now.AddDays(-30),UpdatedAt=TestData.Now,Version=2 });
    }

    [Fact, UnitCase("FN-030-01", "UTCID05", "N", Pre = "Member company of association T", Input = "Validate a COMPANY target for T",
        Return = "Target valid for T", Exception = "None")]
    public async Task FN030_01_UTCID05_ValidatesCompanyOnlyInItsAssociation()
    {
        Seed();

        var result = await new ValidateCommunityTargetsQueryHandler(new FakeProjections(_store)).Handle(new(TestData.TenantId, [new("COMPANY", TestData.CompanyId)]), default);

        Assert.True(Assert.Single(result.Targets).IsValid);
        Assert.Equal(TestData.TenantId, result.TenantId);
    }

}
