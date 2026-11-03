namespace BizConnect.PlatformTenant.Application.Features.TenantOperations;
public sealed record EffectiveFeatureResponse(Guid FeatureId, string Code, string Name, bool IsEnabled, string Source, bool TenantEnabled, bool OperationalEnabled)
{
    // Keep IsEnabled as the legacy platform-entitlement alias, not operational availability.
    public bool PlatformEnabled => IsEnabled;
}
