using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetVerifiedCompany;

namespace BizConnect.CompanyMembership.UnitTests.Features.Companies.Queries.GetVerifiedCompany;

public sealed class GetVerifiedCompanyQueryHandlerTests
{
    private readonly CompaniesWorld _w = new();

    [Fact]
    public async Task ReturnsVerifiedCompanyAndMembershipHistory()
    {
        _w.Store.Seed(TestData.Company());

        var result = await new GetVerifiedCompanyQueryHandler(_w.Actions(), _w.Store, _w.Actor).Handle(new(TestData.CompanyId), default);

        Assert.Equal(TestData.CompanyId, result.Profile.Company.CompanyId);
        Assert.Empty(result.Memberships);
        Assert.Equal(0, _w.Store.Saves);
    }
}
