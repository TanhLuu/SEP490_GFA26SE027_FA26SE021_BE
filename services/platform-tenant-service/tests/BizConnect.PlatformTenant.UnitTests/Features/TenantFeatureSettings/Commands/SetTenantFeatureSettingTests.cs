using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Application.Features.TenantFeatureSettings.Commands.SetTenantFeatureSetting;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantFeatureSettings.Commands;

// FN-017-02 Configure association features
public sealed class SetTenantFeatureSettingTests
{
    private readonly TenantOperationsWorld _w = new();

    private Task<EffectiveFeatureResponse> Save(string code = "VOTING", bool enabled = false) =>
        new SetTenantFeatureSettingCommandHandler(_w.Store, _w.Store, _w.Access(), _w.Clock, _w.Actions()).Handle(new(TestData.TenantId, code, new(enabled)), default);

    [Fact, UnitCase("FN-017-02", "UTCID05", "N", Pre = "Valid stored state", Input = "Disable purchased VOTING",
        Return = "Preference saved under canonical key", Exception = "None")]
    public async Task FN017_02_UTCID05_StoresCanonicalTenantPreference()
    {
        TestData.Grant(_w.Store, "VOTING");

        var result = await Save();

        Assert.True(result.PlatformEnabled);
        Assert.False(result.OperationalEnabled);
        Assert.Equal(("feature.VOTING.enabled", false), (Assert.Single(_w.Store.Preferences).SettingKey, _w.Store.Preferences[0].IsEnabled));
        Assert.Equal(1, _w.Store.Saves);
    }
}
