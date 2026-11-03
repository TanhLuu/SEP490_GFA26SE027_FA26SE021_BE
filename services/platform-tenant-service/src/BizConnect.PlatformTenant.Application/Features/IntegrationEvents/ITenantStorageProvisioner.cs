namespace BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
/// <summary>Makes the association's data storage in other services ready (its own schema in each service with isolated
/// storage). Must succeed before the association is activated; it is idempotent and safe to retry.</summary>
public interface ITenantStorageProvisioner
{
    Task EnsureReadyAsync(Guid tenantId, CancellationToken cancellationToken);
    /// <summary>Each storage-owning service's state for the association (read only; nothing is created).</summary>
    Task<IReadOnlyList<TenantStorageServiceStatus>> StatusAsync(Guid tenantId, CancellationToken cancellationToken);
}
