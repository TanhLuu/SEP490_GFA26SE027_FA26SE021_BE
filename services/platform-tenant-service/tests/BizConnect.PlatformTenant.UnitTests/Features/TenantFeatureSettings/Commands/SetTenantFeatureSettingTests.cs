using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantFeatureSettings;
using BizConnect.PlatformTenant.Application.Features.TenantFeatureSettings.Commands.SetTenantFeatureSetting;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantFeatureSettings.Commands;

// FN-017-02 Manage feature access per association
public sealed class SetTenantFeatureSettingTests
{
    private readonly TenantOperationsWorld world = new();
    public SetTenantFeatureSettingTests() => world.Actor.Granted.Add(TenantFeaturePermissions.Configure);

    private Task<EffectiveFeatureResponse> Set(string code, bool enabled, Guid? tenant = null) =>
        new SetTenantFeatureSettingCommandHandler(world.Store, world.Store, world.Actor, world.Clock,
            world.Actions(), NullLogger<SetTenantFeatureSettingCommandHandler>.Instance)
            .Handle(new(tenant ?? TestData.TenantId, code, new(enabled)), default);

    [Fact, UnitCase("FN-017-02", "UTCID01", "N", Pre = "SA; purchased AI; another tenant has its own selection", Input = "Disable then enable AI for selected tenant", Return = "Only selected tenant changes; one setting updated", Exception = "None")]
    public async Task FN017_02_UTCID01_StoresCanonicalTenantPreference()
    {
        TestData.Grant(world.Store, "AI_ACCESS");
        var other = TenantSettingRules.Create(Guid.NewGuid(), "feature.AI_ACCESS.enabled", false, TestData.Now);
        world.Store.Preferences.Add(other);
        var disabled = await Set("AI_ACCESS", false);
        Assert.False(disabled.OperationalEnabled);
        Assert.True(disabled.PlatformEnabled);
        var enabled = await Set("AI_ACCESS", true);
        Assert.True(enabled.OperationalEnabled);
        var selected = Assert.Single(world.Store.Preferences, p => p.TenantId == TestData.TenantId);
        Assert.Equal("feature.AI_ACCESS.enabled", selected.SettingKey);
        Assert.True(selected.IsEnabled);
        Assert.False(other.IsEnabled);
        Assert.Equal(2, world.Store.Saves);
    }

    [Fact, UnitCase("FN-017-02", "UTCID02", "A", Pre = "SA; plan excludes AI", Input = "Enable AI", Return = "No setting saved", Exception = "ConflictException")]
    public async Task FN017_02_UTCID02_PreferenceCannotGrantUnpurchasedFeature()
    {
        var feature = TestData.Grant(world.Store, "AI_ACCESS");
        world.Store.Row!.Subscriptions[0].PlanVersion.Features.Clear();
        await Assert.ThrowsAsync<ConflictException>(() => Set(feature.Code, true));
        Assert.Empty(world.Store.Preferences);
        Assert.Equal(0, world.Store.Saves);
    }

    [Fact, UnitCase("FN-017-02", "UTCID03", "A", Pre = "SA; core membership", Input = "Disable MEMBERSHIP_ACTIVATION", Return = "No setting saved", Exception = "ApplicationValidationException")]
    public async Task FN017_02_UTCID03_CoreMembershipCannotBeDisabled()
    {
        await Assert.ThrowsAsync<ApplicationValidationException>(() => Set("MEMBERSHIP_ACTIVATION", false));
        Assert.Equal(0, world.Store.Locks);
        Assert.Equal(0, world.Store.Saves);
    }

    [Fact, UnitCase("FN-017-02", "UTCID04", "A", Pre = "AA still carries retired tenant configure grant", Input = "Disable AI", Return = "Rejected before reading or locking", Exception = "ForbiddenException")]
    public async Task FN017_02_UTCID04_AssociationAdminCannotWriteWithStaleGrant()
    {
        world.Actor.IsSuperAdmin = false;
        world.Actor.Roles = ["ASSOCIATION_ADMIN"];
        await Assert.ThrowsAsync<ForbiddenException>(() => Set("AI_ACCESS", false));
        Assert.Equal(0, world.Store.Reads);
        Assert.Equal(0, world.Store.Locks);
        Assert.Equal(0, world.Store.Saves);
    }

    [Fact, UnitCase("FN-017-02", "UTCID06", "B", Pre = "SA; subscription ends exactly now", Input = "Enable AI", Return = "No setting saved", Exception = "ConflictException")]
    public async Task FN017_02_UTCID06_ExpiredTermCannotBeEnabled()
    {
        TestData.Grant(world.Store, "AI_ACCESS");
        world.Store.Row!.Subscriptions[0].EndsAt = TestData.Now;
        await Assert.ThrowsAsync<ConflictException>(() => Set("AI_ACCESS", true));
        Assert.Empty(world.Store.Preferences);
        Assert.Equal(0, world.Store.Saves);
    }

    [Fact, UnitCase("FN-017-02", "UTCID05", "A", Pre = "SA; target tenant does not exist", Input = "Change another tenant ID", Return = "No setting saved", Exception = "NotFoundException")]
    public async Task FN017_02_UTCID05_UnknownTenantDoesNotChangeExistingSettings()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => Set("AI_ACCESS", false, Guid.NewGuid()));
        Assert.Empty(world.Store.Preferences);
        Assert.Equal(0, world.Store.Saves);
    }
}
