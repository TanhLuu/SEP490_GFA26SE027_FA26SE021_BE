using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Application.Features.AiEntitlements;
public interface IAiEntitlementStore
{
    Task<IReadOnlyList<Guid>> PageAsync(Guid? after, int size, CancellationToken ct);
    Task<T> InLockAsync<T>(Guid tenant, Func<Task<T>> work, CancellationToken ct);
    Task<Tenant[]> LockedTenantAsync(Guid tenant, CancellationToken ct);
    Task<TenantSubscription[]> LockedTermsAsync(Guid tenant, CancellationToken ct);
    Task FenceDefinitionsAsync(Guid tenant, string capability, CancellationToken ct);
    Task<PlanVersion[]> LockedVersionsAsync(Guid version, CancellationToken ct);
    Task<PlanVersionQuota[]> QuotasAsync(Guid version, CancellationToken ct);
    Task<long> NextRevisionAsync(CancellationToken ct);
}
