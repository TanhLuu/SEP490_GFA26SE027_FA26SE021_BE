using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Application.Features.TenantSites;
public interface ITenantSiteWriteStore
{
    Task<Tenant?> TenantAsync(Guid id, CancellationToken ct);
    Task<TenantLandingSettings?> LandingAsync(Guid id, CancellationToken ct);
    void Add(TenantLandingSettings settings);
    Task SaveSubdomainAsync(CancellationToken ct);
    Task SaveLandingAsync(CancellationToken ct);
}
