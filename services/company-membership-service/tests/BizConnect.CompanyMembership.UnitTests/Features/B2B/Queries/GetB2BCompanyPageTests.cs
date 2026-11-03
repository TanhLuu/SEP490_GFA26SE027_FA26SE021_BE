using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.B2B.Queries.GetB2BCompanyPage;

namespace BizConnect.CompanyMembership.UnitTests.Features.B2B.Queries;

// FN-020-03 Configure and view public profile
public sealed class GetB2BCompanyPageTests
{
    private readonly FakeCompanyStore _store=new();
    private Membership Seed(MembershipStatus status=MembershipStatus.ACTIVE)
    {
        _store.Seed(TestData.Company());
        return _store.Seed(new Membership { MembershipId=Guid.NewGuid(),CompanyId=TestData.CompanyId,TenantId=TestData.TenantId,Status=status,CreatedAt=TestData.Now.AddDays(-30),UpdatedAt=TestData.Now,Version=2 });
    }

    [Fact, UnitCase("FN-020-03", "UTCID01", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN020_03_UTCID01_ProjectsCompanyAndMembershipOwnerVersions()
    {
        var member = Seed();
        var source = new FakeProjections(_store);

        var page = await new GetB2BCompanyPageQueryHandler(source).Handle(new(null, 10), default);
        var result = Assert.Single(page);

        Assert.Equal((TestData.CompanyId, 3L), (result.CompanyId, result.SourceVersion));
        Assert.Equal(member.MembershipId, Assert.Single(result.Memberships).MembershipId);
        Assert.Equal(0, _store.Saves);
    }

    [Fact, UnitCase("FN-020-03", "UTCID02", "B", Pre = "Valid stored state", Input = "101 companies",
        Return = "No projection page", Exception = "BusinessException:400")]
    public async Task FN020_03_UTCID02_OversizedPageIsRejected()
    {
        await Expect.Failure(() => new GetB2BCompanyPageQueryHandler(new FakeProjections(_store)).Handle(new(null, 101), default), "INVALID_PAGINATION");
    }
}
