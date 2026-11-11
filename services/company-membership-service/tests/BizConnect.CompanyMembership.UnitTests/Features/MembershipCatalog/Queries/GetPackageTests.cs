using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.GetPackage;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipCatalog.Queries;

// FN-027-01 Create and edit membership packages, benefits
public sealed class GetPackageTests
{
    private readonly MembershipCatalogWorld _w = new();

    [Fact, UnitCase("FN-027-01", "UTCID03", "N", Pre = "Package version with 10 AI questions and 5 connection requests", Input = "Open the package",
        Return = "Allowances shown from the version", Exception = "None")]
    public async Task FN027_01_UTCID03_HydratesAllowancesFromImmutableOffer()
    {
        var package = TestData.Package(_w.Store);

        var result = await new GetPackageQueryHandler(_w.Actions()).Handle(new(TestData.TenantId, package.PackageId), default);

        Assert.Equal((package.PackageId, 10L, 5L), (result.PackageId, result.AiQuestionsPerMonth, result.ConnectionRequestsPerMonth));
        Assert.Equal(0, _w.Store.Saves);
    }
}
