using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
public interface ITenantWorkspaceStore
{
    Task<Tenant?> ReadAsync(Guid id, bool tracking, CancellationToken ct);
    Task<TenantBranding?> PublicBrandingAsync(string subdomain, CancellationToken ct);
    Task<T> InLockAsync<T>(Guid id, Func<Task<T>> work, CancellationToken ct);
    void Add(object entity);
    Task SaveAsync(CancellationToken ct);
}
