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
}
