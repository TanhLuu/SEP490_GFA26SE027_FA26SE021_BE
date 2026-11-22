namespace BizConnect.PlatformTenant.Application.Features.TenantSites;
public interface ITenantSiteStore
{
    Task<TenantSiteView?> FindActiveAsync(string subdomain, CancellationToken ct);
    Task<TenantSubdomainView?> GetAsync(Guid tenantId, CancellationToken ct);
    Task<bool> IsTakenAsync(string subdomain, Guid exceptTenantId, CancellationToken ct);
    Task<LandingSettingsView?> GetLandingAsync(Guid tenantId, CancellationToken ct);
}
