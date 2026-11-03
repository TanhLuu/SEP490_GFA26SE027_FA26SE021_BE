using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Application.Features.TenantAccess;
public interface ITenantPolicyStore
{
    Task<T> InSnapshotAsync<T>(Func<Task<T>> work, CancellationToken ct);
    Task<Tenant?> TenantAsync(Guid id, CancellationToken ct);
    Task<TenantSubscription[]> TermsAsync(Guid id, bool activeOnly, CancellationToken ct);
}
