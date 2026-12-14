using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Community.Queries.GetMemberOwnerAccounts;

namespace BizConnect.CompanyMembership.UnitTests.Features.Community.Queries.GetMemberOwnerAccounts;

public sealed class GetMemberOwnerAccountsQueryHandlerTests
{
    private readonly FakeCompanyStore _store=new();
    private Membership Seed(MembershipStatus status=MembershipStatus.ACTIVE)
    {
        _store.Seed(TestData.Company());
        return _store.Seed(new Membership { MembershipId=Guid.NewGuid(),CompanyId=TestData.CompanyId,TenantId=TestData.TenantId,Status=status,CreatedAt=TestData.Now.AddDays(-30),UpdatedAt=TestData.Now,Version=2 });
    }

    private void Member(Guid company)
    {
        var c = TestData.Company();
        c.CompanyId = company;
        _store.Seed(c);
        _store.Seed(new Membership { MembershipId = Guid.NewGuid(), CompanyId = company, TenantId = TestData.TenantId, Status = MembershipStatus.ACTIVE, CreatedAt = TestData.Now.AddDays(-30), UpdatedAt = TestData.Now, Version = 2 });
    }

    [Fact]
    public async Task PagesContinueAfterTheLastCompanyOfThePreviousPage()
    {
        var source = new FakeProjections(_store);
        var ids = Enumerable.Range(0, 150).Select(_ => Guid.NewGuid()).OrderBy(x => x.ToString("D"), StringComparer.Ordinal).ToArray();
        foreach (var id in ids)
            Member(id);
        var handler = new GetMemberOwnerAccountsQueryHandler(source, source);

        var first = await handler.Handle(new(TestData.TenantId, 1), default);
        // A company that joins before the cursor while the fan-out runs must not push anyone off the next page.
        Member(Guid.Empty);
        var second = await handler.Handle(new(TestData.TenantId, 2, After: first.NextAfter), default);

        Assert.Equal((true, ids[99]), (first.HasMore, first.NextAfter!.Value));
        Assert.Equal(ids[100..], second.CompanyIds);
        Assert.Equal(((Guid?)null, false), (second.NextAfter, second.HasMore));
    }

    [Fact]
    public async Task ExpiryWindowIsBounded()
    {
        var source = new FakeProjections(_store);

        await Expect.Failure(() => new GetMemberOwnerAccountsQueryHandler(source, source).Handle(new(TestData.TenantId, 1, null, 91), default), "INVALID_COMMUNITY_CRITERIA");
    }
}
