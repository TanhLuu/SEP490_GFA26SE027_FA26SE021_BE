using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.GetMembershipOptions;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipCatalog.Queries.GetMembershipOptions;

public sealed class GetMembershipOptionsQueryHandlerTests
{
    private readonly MembershipCatalogWorld _w = new();

    [Fact]
    public async Task ReturnsPaidOptionsForVerifiedBusiness()
    {
        TestData.ApprovedBusiness(_w.Store);
        var package = TestData.Package(_w.Store);

        var result = await new GetMembershipOptionsQueryHandler(_w.Actions(), _w.Store, _w.Actor, _w.Tenants).Handle(new(TestData.CompanyId, TestData.TenantId), default);

        Assert.Equal(package.PackageId, Assert.Single(result.Packages).PackageId);
        Assert.Equal("PACKAGE_VERSION_PRICE", result.AuthoritativeFeeStatus);
        Assert.Equal(0, _w.Store.Saves);
    }
}
