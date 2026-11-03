namespace BizConnect.PlatformTenant.Application.Features.TenantProvisioning;
public interface IProvisioningMaintenanceStore
{
    Task<Guid[]> ReadyAsync(CancellationToken ct);
    void Clear();
}
