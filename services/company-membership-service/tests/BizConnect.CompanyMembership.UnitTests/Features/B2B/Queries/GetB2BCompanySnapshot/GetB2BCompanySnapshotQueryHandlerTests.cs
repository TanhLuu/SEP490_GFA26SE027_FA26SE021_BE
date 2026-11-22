using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.B2B;
using BizConnect.CompanyMembership.Application.Features.B2B.Queries.GetB2BCompanySnapshot;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests.Features.B2B.Queries.GetB2BCompanySnapshot;

public sealed class GetB2BCompanySnapshotQueryHandlerTests
{
    private readonly FakeCompanyStore _store = new();

    private Task<B2BCompanySnapshot> Handle(Guid companyId) =>
        new GetB2BCompanySnapshotQueryHandler(new FakeProjections(_store)).Handle(new(companyId), default);

    [Fact]
    public async Task ReturnsSnapshot()
    {
        TestData.ApprovedBusiness(_store);
        TestData.Member(_store);

        var result = await Handle(TestData.CompanyId);

        Assert.Equal(TestData.CompanyId, result.CompanyId);
    }

    [Fact]
    public async Task NotFoundThrows()
    {
        await Expect.Failure(() => Handle(Guid.NewGuid()), "COMPANY_NOT_FOUND");
    }
}
