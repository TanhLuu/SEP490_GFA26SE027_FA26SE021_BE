namespace BizConnect.PlatformTenant.Application.Features.TenantOperations;
public interface ITenantOperationalGate
{
    Task EnsureAsync(Guid tenantId, DateTimeOffset now, CancellationToken cancellationToken);
}
