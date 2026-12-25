namespace BizConnect.PlatformTenant.Application.Features.TenantOperations;
public interface ITenantOperationalGate
{
    Task EnsureAsync(Guid tenantId, DateTimeOffset now, CancellationToken cancellationToken);
    /// <summary>For reads: a suspended association still sees its own data, it only cannot change it.</summary>
    Task EnsureReadableAsync(Guid tenantId, DateTimeOffset now, CancellationToken cancellationToken);
}
