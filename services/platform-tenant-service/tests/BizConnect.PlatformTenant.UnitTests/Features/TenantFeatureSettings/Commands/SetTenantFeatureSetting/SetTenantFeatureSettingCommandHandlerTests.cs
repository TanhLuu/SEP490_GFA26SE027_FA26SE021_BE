using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantFeatureSettings;
using BizConnect.PlatformTenant.Application.Features.TenantFeatureSettings.Commands.SetTenantFeatureSetting;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.UnitTests.Common;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantFeatureSettings.Commands.SetTenantFeatureSetting;

public sealed class SetTenantFeatureSettingCommandHandlerTests
{
    private readonly TenantOperationsWorld world = new();
    public SetTenantFeatureSettingCommandHandlerTests() => world.Actor.Granted.Add(TenantFeaturePermissions.Configure);

    private Task<EffectiveFeatureResponse> Set(string code, bool enabled, Guid? tenant = null) =>
        new SetTenantFeatureSettingCommandHandler(world.Store, world.Store, world.Actor, world.Clock,
            world.Actions(), NullLogger<SetTenantFeatureSettingCommandHandler>.Instance)
            .Handle(new(tenant ?? TestData.TenantId, code, new(enabled)), default);

    [Fact]
    public async Task StoresCanonicalTenantPreference()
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

    [Fact]
    public async Task PreferenceCannotGrantUnpurchasedFeature()
    {
        var feature = TestData.Grant(world.Store, "AI_ACCESS");
        world.Store.Row!.Subscriptions[0].PlanVersion.Features.Clear();
        await Assert.ThrowsAsync<ConflictException>(() => Set(feature.Code, true));
        Assert.Empty(world.Store.Preferences);
        Assert.Equal(0, world.Store.Saves);
    }

    [Fact]
    public async Task CoreMembershipCannotBeDisabled()
    {
        await Assert.ThrowsAsync<ApplicationValidationException>(() => Set("MEMBERSHIP_ACTIVATION", false));
        Assert.Equal(0, world.Store.Locks);
        Assert.Equal(0, world.Store.Saves);
    }

    [Fact]
    public async Task AssociationAdminCannotWriteWithStaleGrant()
    {
        world.Actor.IsSuperAdmin = false;
        world.Actor.Roles = ["ASSOCIATION_ADMIN"];
        await Assert.ThrowsAsync<ForbiddenException>(() => Set("AI_ACCESS", false));
        Assert.Equal(0, world.Store.Reads);
        Assert.Equal(0, world.Store.Locks);
        Assert.Equal(0, world.Store.Saves);
    }

    [Fact]
    public async Task ExpiredTermCannotBeEnabled()
    {
        TestData.Grant(world.Store, "AI_ACCESS");
        world.Store.Row!.Subscriptions[0].EndsAt = TestData.Now;
        await Assert.ThrowsAsync<ConflictException>(() => Set("AI_ACCESS", true));
        Assert.Empty(world.Store.Preferences);
        Assert.Equal(0, world.Store.Saves);
    }

    [Fact]
    public async Task UnknownTenantDoesNotChangeExistingSettings()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => Set("AI_ACCESS", false, Guid.NewGuid()));
        Assert.Empty(world.Store.Preferences);
        Assert.Equal(0, world.Store.Saves);
    }
}
