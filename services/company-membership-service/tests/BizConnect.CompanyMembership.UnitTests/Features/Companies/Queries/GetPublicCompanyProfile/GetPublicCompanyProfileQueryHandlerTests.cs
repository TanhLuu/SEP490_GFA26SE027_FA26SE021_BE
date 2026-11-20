using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetPublicCompanyProfile;

namespace BizConnect.CompanyMembership.UnitTests.Features.Companies.Queries.GetPublicCompanyProfile;

public sealed class GetPublicCompanyProfileQueryHandlerTests
{
    private readonly CompaniesWorld _w = new();
    private readonly FakeRepresentative _representative=new();

    private Task<PublicProfile> Read() =>
        new GetPublicCompanyProfileQueryHandler(_w.Actions(), _representative).Handle(new(TestData.CompanyId), default);

    [Fact]
    public async Task RedactsFieldsWithoutExplicitConsent()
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
