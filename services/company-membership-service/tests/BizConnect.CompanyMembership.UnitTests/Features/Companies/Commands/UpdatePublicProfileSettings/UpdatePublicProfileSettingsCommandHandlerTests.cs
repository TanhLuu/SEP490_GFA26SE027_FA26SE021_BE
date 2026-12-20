using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.Companies.Commands.UpdatePublicProfileSettings;

namespace BizConnect.CompanyMembership.UnitTests.Features.Companies.Commands.UpdatePublicProfileSettings;

/// <summary>
/// Public visibility flags must all be supplied and can reveal only fields that contain a value.
/// </summary>
[Trait("Scope", "Core")]
public sealed class UpdatePublicProfileSettingsCommandHandlerTests
{
    private readonly CompaniesWorld _w = new();

    private Task<CompanyView> Update() =>
        new UpdatePublicProfileSettingsCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock).Handle(new(TestData.CompanyId, new()
        {
            Version = 3,
            ShowDescription = true,
            ShowFoundedDate = true,
            ShowEmail = true,
            ShowPhone = false,
            ShowAddress = false,
            ShowRepresentative = false
        }), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task SavesExplicitVisibilityAndAudit()
    {
        _w.Store.Seed(TestData.Company());

        var result = await Update();

        Assert.True(result.PublicShowEmail);
        Assert.False(result.PublicShowPhone);
        Assert.Equal(4, result.Version);
        Assert.Equal("PUBLIC_SETTINGS", Assert.Single(_w.Store.Rows<CompanyProfileChange>()).Field);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task EmptyFieldCannotBeMadePublic()
    {
        var row = TestData.Company();
        row.Email = null;
        _w.Store.Seed(row);

        await Expect.Failure(() => Update(), "PUBLIC_PROFILE_FIELD_EMPTY");
        Assert.False(_w.Store.Rows<Company>().Single().PublicShowEmail);
        Assert.Empty(_w.Store.Added);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task AllVisibilityFlagsAreRequired()
    {
        _w.Store.Seed(TestData.Company());

        await Expect.Failure(() =>
            new UpdatePublicProfileSettingsCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock)
                .Handle(new(TestData.CompanyId, new() { Version = 3 }), default),
            "PUBLIC_PROFILE_SETTINGS_REQUIRED", 400);
        Assert.Equal(0, _w.Store.Saves);
    }
}
