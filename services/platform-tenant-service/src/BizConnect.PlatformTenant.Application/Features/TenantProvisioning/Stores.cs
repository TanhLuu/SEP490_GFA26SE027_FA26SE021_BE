using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;
using MediatR;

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

public interface IActivationSessionStore
{
    Task<T> InTransactionAsync<T>(Func<Task<T>> work, CancellationToken ct, Func<Exception, Task<T>> concurrency, Func<Exception, Task<T>> update);
}
