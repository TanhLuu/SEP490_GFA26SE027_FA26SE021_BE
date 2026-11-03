using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Application.Features.Tenants;
public interface IManagedTenantStore
{
    Task<AssociationRegistration?> RegistrationByTenantAsync(Guid tenant, CancellationToken ct);
    Task<AssociationRegistration?> RegistrationAsync(Guid id, bool locked, CancellationToken ct);
    Task<Tenant> LockTenantAsync(Guid id, CancellationToken ct);
    Task<bool> LegalApprovedAsync(Guid id, CancellationToken ct);
    Task<TenantSubscription?> InitialTermAsync(Guid tenant, CancellationToken ct);
    Task<PlanVersion?> VersionAsync(Guid id, CancellationToken ct);
    Task<T> InTransactionAsync<T>(Guid? serializeKey, Func<Task<T>> work, CancellationToken ct);
    void Add(object entity);
    Task SaveAsync(CancellationToken ct);
}
