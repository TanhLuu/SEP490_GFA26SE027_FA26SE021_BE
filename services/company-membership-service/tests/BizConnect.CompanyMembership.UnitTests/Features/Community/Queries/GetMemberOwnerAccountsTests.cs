using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Community.Queries.GetMemberOwnerAccounts;

namespace BizConnect.CompanyMembership.UnitTests.Features.Community.Queries;

// FN-030-01 View member list, profile and history
public sealed class GetMemberOwnerAccountsTests
{
    private readonly FakeCompanyStore _store=new();
    private Membership Seed(MembershipStatus status=MembershipStatus.ACTIVE)
    {
        _store.Seed(TestData.Company());
        return _store.Seed(new Membership { MembershipId=Guid.NewGuid(),CompanyId=TestData.CompanyId,TenantId=TestData.TenantId,Status=status,CreatedAt=TestData.Now.AddDays(-30),UpdatedAt=TestData.Now,Version=2 });
    }

    [Fact, UnitCase("FN-030-01", "UTCID09", "B", Pre = "Expiry window 1–90 days", Input = "expiringWithinDays 91",
        Return = "Rejected before reading", Exception = "BusinessException 400 INVALID_COMMUNITY_CRITERIA")]
    public async Task FN030_01_UTCID09_ExpiryWindowIsBounded()
    {
        var source = new FakeProjections(_store);

        await Expect.Failure(() => new GetMemberOwnerAccountsQueryHandler(source, source).Handle(new(TestData.TenantId, 1, null, 91), default), "INVALID_COMMUNITY_CRITERIA");
    }
}
