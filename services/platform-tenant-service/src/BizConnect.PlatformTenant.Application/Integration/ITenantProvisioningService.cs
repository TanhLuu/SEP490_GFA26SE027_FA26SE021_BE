namespace BizConnect.PlatformTenant.Application.Integration;

public interface ITenantProvisioningService
{
    Task<TenantActivationResult> CompleteAsync(
        Guid tenantId,
        CancellationToken cancellationToken);
}
