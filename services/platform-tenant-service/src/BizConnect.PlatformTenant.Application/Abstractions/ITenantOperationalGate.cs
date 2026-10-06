namespace BizConnect.PlatformTenant.Application.Abstractions;

public interface ITenantOperationalGate
{
    Task EnsureAsync(Guid tenantId, DateTimeOffset now, CancellationToken cancellationToken);
}
