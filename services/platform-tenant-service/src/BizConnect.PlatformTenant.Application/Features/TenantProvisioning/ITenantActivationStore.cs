using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Application.Features.TenantProvisioning;
public interface ITenantActivationStore
{
    Task<InboxMessage?> InboxAsync(Guid eventId, bool tracking, CancellationToken ct);
    Task<Tenant?> TenantAsync(Guid id, bool locked, CancellationToken ct);
    Task<Guid?> SubscriptionOwnerAsync(Guid subscription, CancellationToken ct);
    Task<bool> LegalApprovedAsync(Guid tenant, CancellationToken ct);
    Task<bool> PreparationCompletedAsync(Guid tenant, CancellationToken ct);
    Task<Guid?> AdministratorAsync(Guid tenant, CancellationToken ct);
    void Add(object entity);
    Task SaveAsync(CancellationToken ct);
    void Clear();
}
