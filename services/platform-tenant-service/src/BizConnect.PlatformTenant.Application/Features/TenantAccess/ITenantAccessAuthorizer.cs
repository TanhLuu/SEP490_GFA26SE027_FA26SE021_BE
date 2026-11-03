namespace BizConnect.PlatformTenant.Application.Features.TenantAccess;
public interface ITenantAccessAuthorizer
{
    void EnsureTenantAccess(Guid tenantId, string permissionCode);
}
