using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.ListPackages;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipCatalog.Queries;

// FN-027-01 Create and edit membership packages and benefits (AA)
public sealed class ListPackagesTests
{
    private readonly MembershipCatalogWorld _w = new();

    [Fact, UnitCase("FN-027-01", "UTCID06", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN027_01_UTCID06_ReturnsTenantPackagePageWithPurchasedAllowances()
    {
        var package = TestData.Package(_w.Store);

        var result = await new ListPackagesQueryHandler(_w.Actions(), _w.Actor, new FakeMemberships(_w.Store)).Handle(new(TestData.TenantId, ActiveStatus.ACTIVE, 1, 10), default);

        Assert.Equal((package.PackageId, 10L), (Assert.Single(result.Items).PackageId, result.Items[0].AiQuestionsPerMonth));
        Assert.Equal(1, result.Total);
        Assert.Equal(0, _w.Store.Saves);
    }
}
