using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Tenants;

public sealed class TenantAccessAuthorizer(ICurrentAccount currentAccount)
    : ITenantAccessAuthorizer
{
    private const string AssociationAdminRole = "ASSOCIATION_ADMIN";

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

        var isAssociationAdmin = currentAccount.Roles.Contains(
            AssociationAdminRole,
            StringComparer.OrdinalIgnoreCase);
        // Transitional role baseline applies only to this consumer's known permissions.
        if (currentAccount.TenantId != tenantId
            || (!isAssociationAdmin && !currentAccount.HasPermission(permissionCode)))
        {
            throw new ForbiddenException(
                "The authenticated account does not have access to this tenant.");
        }
    }
}
