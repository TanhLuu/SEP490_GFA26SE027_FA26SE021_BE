using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.Companies.Commands.UpdatePublicProfileSettings;

namespace BizConnect.CompanyMembership.UnitTests.Features.Companies.Commands;

// FN-020-03 Configure and view public profile
public sealed class UpdatePublicProfileSettingsTests
{
    private readonly CompaniesWorld _w = new();

    private Task<CompanyView> Update() =>
        new UpdatePublicProfileSettingsCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock).Handle(new(TestData.CompanyId, new() { Version = 3, ShowDescription = true, ShowFoundedDate = true, ShowEmail = true, ShowPhone = false, ShowAddress = false, ShowRepresentative = false }), default);

    [Fact, UnitCase("FN-020-03", "UTCID01", "N", Pre = "Own company at version 3", Input = "Show email publicly, hide phone",
        Return = "Visibility saved, version 4; PUBLIC_SETTINGS audit entry", Exception = "None")]
    public async Task FN020_03_UTCID01_SavesExplicitVisibilityAndAudit()
    {
        _w.Store.Seed(TestData.Company());

        var result = await Update();

        Assert.True(result.PublicShowEmail);
        Assert.False(result.PublicShowPhone);
        Assert.Equal(4, result.Version);
        Assert.Equal("PUBLIC_SETTINGS", Assert.Single(_w.Store.Rows<CompanyProfileChange>()).Field);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-020-03", "UTCID03", "A", Pre = "Company has no email", Input = "ShowEmail=true",
        Return = "No visibility change", Exception = "BusinessException:400")]
    public async Task FN020_03_UTCID03_EmptyFieldCannotBeMadePublic()
    {
        var row = TestData.Company();
        row.Email = null;
        _w.Store.Seed(row);

        await Expect.Failure(() => Update(), "PUBLIC_PROFILE_FIELD_EMPTY");
        Assert.False(_w.Store.Rows<Company>().Single().PublicShowEmail);
        Assert.Empty(_w.Store.Added);
        Assert.Equal(0, _w.Store.Saves);
    }
}
