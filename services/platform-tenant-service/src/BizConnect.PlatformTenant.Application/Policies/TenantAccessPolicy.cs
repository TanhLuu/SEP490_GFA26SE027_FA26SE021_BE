using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Policies;
public sealed class TenantAccessPolicy(ICurrentAccount currentAccount) : ITenantAccessAuthorizer
{
    public void EnsureTenantAccess(Guid tenantId, string permissionCode)
    {
        if (!currentAccount.IsAuthenticated || tenantId == Guid.Empty || !TenantPermissions.IsKnown(permissionCode))
        {
            throw new ForbiddenException("The requested tenant permission is not available.");
        }

        if (currentAccount.IsSuperAdmin)
        {
            return;
        }

        // IAM supplies the canonical AA baseline; the role alone never substitutes for its live permissions.
        if (currentAccount.TenantId != tenantId || !currentAccount.HasPermission(permissionCode))
        {
            throw new ForbiddenException("The authenticated account does not have access to this tenant.");
        }
    }
}
