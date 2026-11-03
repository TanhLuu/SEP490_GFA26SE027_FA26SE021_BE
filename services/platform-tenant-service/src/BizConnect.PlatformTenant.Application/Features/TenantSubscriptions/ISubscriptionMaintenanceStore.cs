using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
public interface ISubscriptionMaintenanceStore
{
    Task<Guid[]> DueTenantsAsync(DateTimeOffset now, int batchSize, CancellationToken ct);
    Task<SubscriptionCandidate[]> OverdueAsync(DateTimeOffset now, DateTimeOffset cutoff, int batchSize, CancellationToken ct);
    Task<TenantSubscription[]> RenewalCandidatesAsync(DateTimeOffset now, int batchSize, CancellationToken ct);
}
