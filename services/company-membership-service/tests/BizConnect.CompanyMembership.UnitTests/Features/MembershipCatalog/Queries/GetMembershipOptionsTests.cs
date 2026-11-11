using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.GetMembershipOptions;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipCatalog.Queries;

// FN-027-01 Create and edit membership packages, benefits
public sealed class GetMembershipOptionsTests
{
    private readonly MembershipCatalogWorld _w = new();

    [Fact, UnitCase("FN-027-01", "UTCID02", "N", Pre = "Verified business; one active package", Input = "Business views membership options",
        Return = "Package listed with its version price", Exception = "None")]
    public async Task FN027_01_UTCID02_ReturnsPaidOptionsForVerifiedBusiness()
    {
        TestData.ApprovedBusiness(_w.Store);
        var package = TestData.Package(_w.Store);

        var result = await new GetMembershipOptionsQueryHandler(_w.Actions(), _w.Store, _w.Actor, _w.Tenants).Handle(new(TestData.CompanyId, TestData.TenantId), default);

        Assert.Equal(package.PackageId, Assert.Single(result.Packages).PackageId);
        Assert.Equal("PACKAGE_VERSION_PRICE", result.AuthoritativeFeeStatus);
        Assert.Equal(0, _w.Store.Saves);
    }
}
