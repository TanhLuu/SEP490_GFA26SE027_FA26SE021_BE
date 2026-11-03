using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;

namespace BizConnect.PlatformTenant.Application.Features.TenantStorage;
public static class TenantStorageRules
{
    public static TenantStorageResponse View(Guid tenantId, IReadOnlyList<TenantStorageServiceStatus> services) => new(tenantId, services.All(s => s.Status is "READY" or "SHARED" or "DISABLED"), services);
}
