using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Community.Queries.ValidateCommunityTargets;

namespace BizConnect.CompanyMembership.UnitTests.Features.Community.Queries;

// FN-030-06 Read community eligibility and engagement projections
public sealed class ValidateCommunityTargetsTests
{
    private readonly FakeCompanyStore _store=new();
    private Membership Seed(MembershipStatus status=MembershipStatus.ACTIVE)
    {
        _store.Seed(TestData.Company());
        return _store.Seed(new Membership { MembershipId=Guid.NewGuid(),CompanyId=TestData.CompanyId,TenantId=TestData.TenantId,Status=status,CreatedAt=TestData.Now.AddDays(-30),UpdatedAt=TestData.Now,Version=2 });
    }

    [Fact, UnitCase("FN-030-06", "UTCID06", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN030_06_UTCID06_ValidatesCompanyOnlyInItsAssociation()
    {
        Seed();

        var result = await new ValidateCommunityTargetsQueryHandler(new FakeProjections(_store)).Handle(new(TestData.TenantId, [new("COMPANY", TestData.CompanyId)]), default);

        Assert.True(Assert.Single(result.Targets).IsValid);
        Assert.Equal(TestData.TenantId, result.TenantId);
    }

    [Fact, UnitCase("FN-030-06", "UTCID07", "A", Pre = "Valid stored state", Input = "Unsupported ACCOUNT target",
        Return = "No target lookup", Exception = "BusinessException:400")]
    public async Task FN030_06_UTCID07_UnknownTargetTypeIsRejected()
    {
        await Expect.Failure(() => new ValidateCommunityTargetsQueryHandler(new FakeProjections(_store)).Handle(new(TestData.TenantId, [new("ACCOUNT", Guid.NewGuid())]), default), "INVALID_COMMUNITY_TARGETS");
    }
}
