namespace BizConnect.PlatformTenant.Application.Tenants;

public interface ITenantAccessAuthorizer
{
    void EnsureTenantAccess(Guid tenantId, string permissionCode);
}
