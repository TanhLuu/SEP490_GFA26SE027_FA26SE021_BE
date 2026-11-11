using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetCompanyProfile;

namespace BizConnect.CompanyMembership.UnitTests.Features.Companies.Queries;

// FN-020-01 View and edit company profile
public sealed class GetCompanyProfileTests
{
    private readonly CompaniesWorld _w = new();

    [Fact, UnitCase("FN-020-01", "UTCID02", "N", Pre = "Own company with an approved registration", Input = "Owner opens the company profile",
        Return = "Profile and the approved registration id returned; nothing saved", Exception = "None")]
    public async Task FN020_01_UTCID02_ReturnsOwnedProfileAndOwnedApprovedDossier()
    {
        _w.Store.Seed(TestData.Company());
        var registration = _w.Store.Seed(new BusinessRegistration { RegistrationId = Guid.NewGuid(), CompanyId = TestData.CompanyId, ApplicantAccountId = TestData.AccountId, Status = BusinessRegistrationStatus.APPROVED, ReviewedAt = TestData.Now });

        var result = await new GetCompanyProfileQueryHandler(_w.Actions(), _w.Store, _w.Actor).Handle(new(TestData.CompanyId), default);

        Assert.Equal(TestData.CompanyId, result.Company.CompanyId);
        Assert.Equal(registration.RegistrationId, result.RegistrationId);
        Assert.Equal(0, _w.Store.Saves);
    }
}
