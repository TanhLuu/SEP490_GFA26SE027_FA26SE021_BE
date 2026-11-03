namespace BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
/// <summary>Default when no storage provisioning is configured: shared storage is always ready.</summary>
public sealed class SharedTenantStorage : ITenantStorageProvisioner
{
    public Task EnsureReadyAsync(Guid tenantId, CancellationToken cancellationToken) => Task.CompletedTask;
    public Task<IReadOnlyList<TenantStorageServiceStatus>> StatusAsync(Guid tenantId, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<TenantStorageServiceStatus>>([]);
}
