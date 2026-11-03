using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminTenants;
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

public sealed record ProvisionedAdministrator(Guid AccountId, bool EmailAccepted);
public interface IAdministratorProvisioning
{
    Task<ProvisionedAdministrator> ProvisionAsync(Guid command, Guid tenant, Guid actor, string email, string name, CancellationToken ct);
}
