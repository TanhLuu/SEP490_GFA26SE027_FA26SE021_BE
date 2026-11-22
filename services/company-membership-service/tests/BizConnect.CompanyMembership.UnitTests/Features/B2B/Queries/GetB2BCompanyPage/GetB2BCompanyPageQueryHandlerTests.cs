using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.B2B.Queries.GetB2BCompanyPage;

namespace BizConnect.CompanyMembership.UnitTests.Features.B2B.Queries.GetB2BCompanyPage;

public sealed class GetB2BCompanyPageQueryHandlerTests
{
    private readonly FakeCompanyStore _store=new();
    private Membership Seed(MembershipStatus status=MembershipStatus.ACTIVE)
    {
        _store.Seed(TestData.Company());
        return _store.Seed(new Membership { MembershipId=Guid.NewGuid(),CompanyId=TestData.CompanyId,TenantId=TestData.TenantId,Status=status,CreatedAt=TestData.Now.AddDays(-30),UpdatedAt=TestData.Now,Version=2 });
    }

    [Fact]
    public async Task OversizedPageIsRejected()
    {
        await Expect.Failure(() => new GetB2BCompanyPageQueryHandler(new FakeProjections(_store)).Handle(new(null, 101), default), "INVALID_PAGINATION");
    }
}
