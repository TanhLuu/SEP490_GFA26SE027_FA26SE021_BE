using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
public interface ISubscriptionReadStore
{
    Task<bool> ExistsAsync(Guid tenant, CancellationToken ct);
    Task<SubscriptionPageData> PageAsync(Guid tenant, int page, int size, CancellationToken ct);
    Task<TenantSubscription?> FindAsync(Guid tenant, Guid id, CancellationToken ct);
    Task<TenantSubscription[]> ActiveAsync(Guid tenant, CancellationToken ct);
    Task<Tenant?> TenantAsync(Guid tenant, CancellationToken ct);
    Task<PlanVersion?> RenewalTargetAsync(Guid plan, DateTimeOffset now, CancellationToken ct);
    Task<PlanVersion> VersionDetailsAsync(Guid version, CancellationToken ct);
}
