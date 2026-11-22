using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
public interface ISubscriptionWriteStore
{
    Task<Tenant?> LockTenantAsync(Guid id, CancellationToken ct);
    Task LockPlanAsync(Guid id, CancellationToken ct);
    Task<PlanVersion?> LockVersionAsync(Guid id, CancellationToken ct);
    Task<PlanVersion> TrackedVersionAsync(Guid id, CancellationToken ct);
    void Add(object entity);
    Task SaveAsync(CancellationToken ct);
}
