using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Tenants;

public static class TenantFeaturePreferences
{
    public static string Key(string canonicalCode) => $"feature.{canonicalCode}.enabled";

    public static void EnsureGenericKeyAllowed(string key)
    {
        if (key.Trim().StartsWith("feature.", StringComparison.OrdinalIgnoreCase))
            throw new ApplicationValidationException("The feature.* namespace is reserved. Use the feature-settings API.");
    }

    public static void EnsureCanWrite(TenantStatus status, bool platformEnabled, bool enabled)
    {
        if (status != TenantStatus.ACTIVE)
            throw new ConflictException("Tenant must be ACTIVE to configure feature preferences.");
        if (enabled && !platformEnabled)
            throw new ConflictException("The platform entitlement does not allow enabling this feature.");
    }

    public static EffectiveFeatureResponse Resolve(FeatureDefinition feature, bool baseline,
        TenantFeatureOverride? effectiveOverride, TenantSetting? preference, TenantStatus status)
    {
        var platformEnabled = effectiveOverride?.IsEnabled ?? baseline;
        // Missing preference preserves existing availability. Malformed legacy values fail closed.
        var tenantEnabled = preference is null || (preference.ValueType == TenantSettingValueType.BOOLEAN
            && bool.TryParse(preference.SettingValue, out var enabled) && enabled);
        return new EffectiveFeatureResponse(feature.FeatureId, feature.Code, feature.Name, platformEnabled,
            effectiveOverride is null ? "PLAN" : "OVERRIDE", effectiveOverride?.OverrideId,
            effectiveOverride?.EffectiveFrom, effectiveOverride?.EffectiveTo, tenantEnabled,
            status == TenantStatus.ACTIVE && platformEnabled && tenantEnabled);
    }
}
