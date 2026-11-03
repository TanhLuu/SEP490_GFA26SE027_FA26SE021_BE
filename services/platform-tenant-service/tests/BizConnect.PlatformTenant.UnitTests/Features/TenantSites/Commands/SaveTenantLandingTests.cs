using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Policies;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Application.Features.TenantSites;
using BizConnect.PlatformTenant.Application.Features.TenantSites.Commands.SaveTenantLanding;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantSites.Commands;

// FN-014-01 Update permitted information and branding
public sealed class SaveTenantLandingTests
{
    private readonly FakeTenantStore _store = new();
    private readonly TestAccount _actor = new();
    private readonly TestClock _clock = new();

    private Task<LandingSettingsView> Save(long? version = null) =>
        new SaveTenantLandingCommandHandler(new TenantAccessPolicy(_actor), _clock, _store).Handle(new(TestData.TenantId, new(version, "Connect businesses", true, false, true, true, false)), default);

    [Fact, UnitCase("FN-014-01", "UTCID02", "N", Pre = "No settings saved for tenant", Input = "Landing sections and tagline",
        Return = "Tenant-owned settings saved", Exception = "None")]
    public async Task FN014_01_UTCID02_FirstSaveCreatesTenantOwnedSettings()
    {
        var result = await Save();

        Assert.False(result.IsDefault);
        Assert.Equal(("Connect businesses", false, false), (result.Tagline, result.ShowPackages, result.ShowFeaturedMembers));
        Assert.Equal(result.Version, _store.Landing!.Version);
        Assert.Equal(1, _store.Saves);
    }

    [Fact, UnitCase("FN-014-01", "UTCID03", "A", Pre = "Settings already exist at a later version", Input = "Expected version 0",
        Return = "No save", Exception = "ConflictException")]
    public async Task FN014_01_UTCID03_StaleSettingsAreNotOverwritten()
    {
        _store.Landing = TenantLandingSettingsRules.Create(TestData.TenantId);

        await Assert.ThrowsAsync<ConflictException>(() => Save(_store.Landing.Version + 1));
        Assert.Equal(0, _store.Saves);
    }
}
