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

    [Fact, UnitCase("FN-020-03", "UTCID04", "B", Pre = "B2B company directory page size is 1–100", Input = "Request page size 101",
        Return = "No page returned", Exception = "BusinessException 400 INVALID_PAGINATION")]
    public async Task FN020_03_UTCID04_OversizedPageIsRejected()
    {
        await Expect.Failure(() => new GetB2BCompanyPageQueryHandler(new FakeProjections(_store)).Handle(new(null, 101), default), "INVALID_PAGINATION");
    }
}
