namespace BizConnect.PlatformTenant.Application.Integration;

/// <summary>Makes the association's data storage in other services ready (its own schema in each service with isolated
/// storage). Must succeed before the association is activated; it is idempotent and safe to retry.</summary>
public interface ITenantStorageProvisioner
{
    Task EnsureReadyAsync(Guid tenantId, CancellationToken cancellationToken);

    /// <summary>Each storage-owning service's state for the association (read only; nothing is created).</summary>
    Task<IReadOnlyList<TenantStorageServiceStatus>> StatusAsync(Guid tenantId, CancellationToken cancellationToken);
}

/// <summary>One service's storage for an association. <paramref name="Status"/>: SHARED, MISSING, PROVISIONING, READY,
/// FAILED, DISABLED (provisioning not enabled for that service) or UNREACHABLE (the service did not answer).</summary>
public sealed record TenantStorageServiceStatus(string Service, string Status, string? SchemaVersion, string? LatestVersion,
    string? FailureCode, DateTimeOffset? UpdatedAt);

/// <summary>Default when no storage provisioning is configured: shared storage is always ready.</summary>
public sealed class SharedTenantStorage : ITenantStorageProvisioner
{
    public Task EnsureReadyAsync(Guid tenantId, CancellationToken cancellationToken) => Task.CompletedTask;

    public Task<IReadOnlyList<TenantStorageServiceStatus>> StatusAsync(Guid tenantId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<TenantStorageServiceStatus>>([]);
}
