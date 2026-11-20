using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetCompanyProfile;

namespace BizConnect.CompanyMembership.UnitTests.Features.Companies.Queries.GetCompanyProfile;

public sealed class GetCompanyProfileQueryHandlerTests
{
    private readonly CompaniesWorld _w = new();

    [Fact]
    public async Task ReturnsOwnedProfileAndOwnedApprovedDossier()
    {
        _w.Store.Seed(TestData.Company());
        var registration = _w.Store.Seed(new BusinessRegistration { RegistrationId = Guid.NewGuid(), CompanyId = TestData.CompanyId, ApplicantAccountId = TestData.AccountId, Status = BusinessRegistrationStatus.APPROVED, ReviewedAt = TestData.Now });

        var result = await new GetCompanyProfileQueryHandler(_w.Actions(), _w.Store, _w.Actor).Handle(new(TestData.CompanyId), default);

        Assert.Equal(TestData.CompanyId, result.Company.CompanyId);
        Assert.Equal(registration.RegistrationId, result.RegistrationId);
        Assert.Equal(0, _w.Store.Saves);
    }
}
