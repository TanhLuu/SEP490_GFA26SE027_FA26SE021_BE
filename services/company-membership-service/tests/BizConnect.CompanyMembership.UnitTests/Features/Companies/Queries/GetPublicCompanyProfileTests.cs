using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetPublicCompanyProfile;

namespace BizConnect.CompanyMembership.UnitTests.Features.Companies.Queries;

// FN-020-03 Configure and view public profile
public sealed class GetPublicCompanyProfileTests
{
    private readonly CompaniesWorld _w = new();
    private readonly FakeRepresentative _representative=new();

    private Task<PublicProfile> Read() =>
        new GetPublicCompanyProfileQueryHandler(_w.Actions(), _representative).Handle(new(TestData.CompanyId), default);

    [Fact, UnitCase("FN-020-03", "UTCID02", "N", Pre = "Company has not chosen to show contact or representative", Input = "Guest opens the public profile",
        Return = "Display name shown; email, phone, address hidden; representative not looked up", Exception = "None")]
    public async Task FN020_03_UTCID02_RedactsFieldsWithoutExplicitConsent()
    {
        _w.Store.Seed(TestData.Company());

        var result = await Read();

        Assert.Equal("Hoa Binh Trading", result.Company.DisplayName);
        Assert.Null(result.Company.Email);
        Assert.Null(result.Company.Phone);
        Assert.Null(result.Company.Address);
        Assert.Empty(_representative.Calls);
    }
}
