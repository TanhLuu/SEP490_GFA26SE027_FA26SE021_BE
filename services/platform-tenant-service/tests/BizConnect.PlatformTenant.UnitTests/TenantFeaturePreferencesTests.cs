using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Tenants;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests;

public sealed class TenantFeaturePreferencesTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    [Theory]
    [InlineData(true, null, null, true, true, true)]
    [InlineData(true, null, false, true, false, false)]
    [InlineData(true, null, true, true, true, true)]
    [InlineData(false, null, null, false, true, false)]
    [InlineData(true, false, true, false, true, false)]
    [InlineData(false, true, null, true, true, true)]
    [InlineData(false, true, false, true, false, false)]
    public void Resolve_SeparatesPlatformPreferenceAndOperationalLayers(bool baseline, bool? overrideEnabled,
        bool? preferenceEnabled, bool platformExpected, bool tenantExpected, bool operationalExpected)
    {
        var tenantId = Guid.NewGuid();
        var feature = FeatureDefinition.Create("VOTING", "Voting", null, CatalogStatus.ACTIVE);
        var tenantOverride = overrideEnabled.HasValue
            ? TenantFeatureOverride.Create(tenantId, feature.FeatureId, overrideEnabled.Value, "Test override",
                Now, null, Guid.NewGuid(), Now) : null;
        var preference = preferenceEnabled.HasValue ? TenantSetting.Create(tenantId,
            TenantFeaturePreferences.Key(feature.Code), preferenceEnabled.Value ? "true" : "false", TenantSettingValueType.BOOLEAN, Now) : null;

        var result = TenantFeaturePreferences.Resolve(feature, baseline, tenantOverride, preference, TenantStatus.ACTIVE);

        Assert.Equal(platformExpected, result.PlatformEnabled);
        Assert.Equal(result.PlatformEnabled, result.IsEnabled);
        Assert.Equal(tenantExpected, result.TenantEnabled);
        Assert.Equal(operationalExpected, result.OperationalEnabled);
        Assert.Equal(overrideEnabled.HasValue ? "OVERRIDE" : "PLAN", result.Source);
        if (tenantOverride is not null) Assert.Equal(overrideEnabled, tenantOverride.IsEnabled);
    }

    [Theory]
    [InlineData(TenantStatus.PENDING)]
    [InlineData(TenantStatus.PROVISIONING)]
    [InlineData(TenantStatus.SUSPENDED)]
    [InlineData(TenantStatus.CLOSING)]
    [InlineData(TenantStatus.CLOSED)]
    public void InactiveTenant_IsNeverOperationalAndCannotMutate(TenantStatus status)
    {
        var feature = FeatureDefinition.Create("VOTING", "Voting", null, CatalogStatus.ACTIVE);
        var result = TenantFeaturePreferences.Resolve(feature, true, null, null, status);
        Assert.True(result.PlatformEnabled);
        Assert.True(result.TenantEnabled);
        Assert.False(result.OperationalEnabled);
        Assert.Throws<ConflictException>(() => TenantFeaturePreferences.EnsureCanWrite(status, true, false));
    }

    [Fact]
    public void EnableWithoutEntitlement_IsRejectedButDisableCanPreserveOptOut()
    {
        Assert.Throws<ConflictException>(() => TenantFeaturePreferences.EnsureCanWrite(TenantStatus.ACTIVE, false, true));
        TenantFeaturePreferences.EnsureCanWrite(TenantStatus.ACTIVE, false, false);
        TenantFeaturePreferences.EnsureCanWrite(TenantStatus.ACTIVE, true, true);
    }

    [Theory]
    [InlineData("feature.VOTING.enabled")]
    [InlineData("FEATURE.VOTING.ENABLED")]
    [InlineData(" feature.VOTING.enabled ")]
    [InlineData("feature.arbitrary")]
    public void GenericSettings_RejectReservedNamespace(string key) =>
        Assert.Throws<ApplicationValidationException>(() => TenantFeaturePreferences.EnsureGenericKeyAllowed(key));

    [Fact]
    public void GenericSettings_AllowUnrelatedKey() => TenantFeaturePreferences.EnsureGenericKeyAllowed("notifications.enabled");

    [Fact]
    public void MalformedLegacyPreference_FailsClosed()
    {
        var feature = FeatureDefinition.Create("VOTING", "Voting", null, CatalogStatus.ACTIVE);
        var preference = TenantSetting.Create(Guid.NewGuid(), TenantFeaturePreferences.Key(feature.Code),
            "true", TenantSettingValueType.STRING, Now);
        Assert.False(TenantFeaturePreferences.Resolve(feature, true, null, preference, TenantStatus.ACTIVE).OperationalEnabled);
    }
}
