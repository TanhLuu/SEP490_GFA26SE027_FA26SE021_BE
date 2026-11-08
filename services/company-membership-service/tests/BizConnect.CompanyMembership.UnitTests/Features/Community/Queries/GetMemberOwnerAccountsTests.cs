using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Community.Queries.GetMemberOwnerAccounts;

namespace BizConnect.CompanyMembership.UnitTests.Features.Community.Queries;

// FN-030-06 Read community eligibility and engagement projections
public sealed class GetMemberOwnerAccountsTests
{
    private readonly FakeCompanyStore _store=new();
    private Membership Seed(MembershipStatus status=MembershipStatus.ACTIVE)
    {
        _store.Seed(TestData.Company());
        return _store.Seed(new Membership { MembershipId=Guid.NewGuid(),CompanyId=TestData.CompanyId,TenantId=TestData.TenantId,Status=status,CreatedAt=TestData.Now.AddDays(-30),UpdatedAt=TestData.Now,Version=2 });
    }

    [Fact, UnitCase("FN-030-06", "UTCID05", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN030_06_UTCID05_ResolvesOwnersOfActiveMembers()
    {
        Seed();
        var source = new FakeProjections(_store);
        source.Owners[TestData.CompanyId] = new(TestData.CompanyId, TestData.AccountId, "owner@example.com", "An Nguyen");

        var result = await new GetMemberOwnerAccountsQueryHandler(source, source).Handle(new(TestData.TenantId, 1, null), default);

        Assert.Equal(TestData.AccountId, Assert.Single(result.AccountIds));
        Assert.False(result.HasMore);
        Assert.Equal(TestData.CompanyId, Assert.Single(source.OwnerCalls).Companies.Single());
    }

    [Fact, UnitCase("FN-030-06", "UTCID10", "N", Pre = "Active member whose term ends in 10 days", Input = "expiringWithinDays 30 / 5",
        Return = "Included within 30 days with its owner pair; excluded within 5 days", Exception = "None")]
    public async Task FN030_06_UTCID10_FiltersMembersEndingSoon()
    {
        var membership = Seed();
        membership.EndsAt = TestData.Now.AddDays(10);
        var source = new FakeProjections(_store) { ExpiringNow = TestData.Now };
        source.Owners[TestData.CompanyId] = new(TestData.CompanyId, TestData.AccountId, "owner@example.com", "An Nguyen");
        var handler = new GetMemberOwnerAccountsQueryHandler(source, source);

        var soon = await handler.Handle(new(TestData.TenantId, 1, null, 30), default);
        var later = await handler.Handle(new(TestData.TenantId, 1, null, 5), default);

        Assert.Equal(new(TestData.CompanyId, TestData.AccountId), Assert.Single(soon.Owners!));
        Assert.Empty(later.AccountIds);
    }

    [Fact, UnitCase("FN-030-06", "UTCID11", "B", Pre = "Expiry window 1–90 days", Input = "expiringWithinDays 91",
        Return = "Rejected before reading", Exception = "BusinessException 400 INVALID_COMMUNITY_CRITERIA")]
    public async Task FN030_06_UTCID11_ExpiryWindowIsBounded()
    {
        var source = new FakeProjections(_store);

        await Expect.Failure(() => new GetMemberOwnerAccountsQueryHandler(source, source).Handle(new(TestData.TenantId, 1, null, 91), default), "INVALID_COMMUNITY_CRITERIA");
    }
}
