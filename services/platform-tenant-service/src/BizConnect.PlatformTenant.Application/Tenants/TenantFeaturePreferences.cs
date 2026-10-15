using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Tenants;

public static class TenantFeaturePreferences
{
    public static string Key(string canonicalCode) => $"feature.{canonicalCode}.enabled";

    public static void EnsureCanWrite(TenantStatus status, bool platformEnabled, bool enabled)
    {
        if (status != TenantStatus.ACTIVE)
            throw new ConflictException("Tenant must be ACTIVE to configure feature preferences.");
        if (enabled && !platformEnabled)
            throw new ConflictException("The platform entitlement does not allow enabling this feature.");
    }

    public static EffectiveFeatureResponse Resolve(FeatureDefinition feature, bool baseline,
        TenantSetting? preference, TenantStatus status)
    {
        var platformEnabled = baseline;
        // Missing preference preserves existing availability.
        var tenantEnabled = preference is null || preference.IsEnabled;
        return new EffectiveFeatureResponse(feature.FeatureId, feature.Code, feature.Name, platformEnabled,
            "PLAN", null, null, null, tenantEnabled,
            status == TenantStatus.ACTIVE && platformEnabled && tenantEnabled);
    }
}
