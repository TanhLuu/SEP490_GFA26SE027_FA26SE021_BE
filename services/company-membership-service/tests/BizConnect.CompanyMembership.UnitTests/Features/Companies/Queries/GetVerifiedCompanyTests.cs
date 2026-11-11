using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetVerifiedCompany;

namespace BizConnect.CompanyMembership.UnitTests.Features.Companies.Queries;

// FN-021-01 Look up approved company profiles
public sealed class GetVerifiedCompanyTests
{
    private readonly CompaniesWorld _w = new();

    [Fact, UnitCase("FN-021-01", "UTCID01", "N", Pre = "Verified company without memberships", Input = "SA opens the verified company",
        Return = "Profile returned with empty membership history", Exception = "None")]
    public async Task FN021_01_UTCID01_ReturnsVerifiedCompanyAndMembershipHistory()
    {
        _w.Store.Seed(TestData.Company());

        var result = await new GetVerifiedCompanyQueryHandler(_w.Actions(), _w.Store, _w.Actor).Handle(new(TestData.CompanyId), default);

        Assert.Equal(TestData.CompanyId, result.Profile.Company.CompanyId);
        Assert.Empty(result.Memberships);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-021-01", "UTCID02", "A", Pre = "Company not verified yet", Input = "SA opens it as a verified company",
        Return = "Not shown", Exception = "BusinessException 404 COMPANY_NOT_FOUND")]
    public async Task FN021_01_UTCID02_UnverifiedCompanyIsHidden()
    {
        var row = TestData.Company();
        row.VerifiedAt = null;
        _w.Store.Seed(row);

        await Expect.Failure(() => new GetVerifiedCompanyQueryHandler(_w.Actions(), _w.Store, _w.Actor).Handle(new(TestData.CompanyId), default), "COMPANY_NOT_FOUND", status: 404);
    }
}
