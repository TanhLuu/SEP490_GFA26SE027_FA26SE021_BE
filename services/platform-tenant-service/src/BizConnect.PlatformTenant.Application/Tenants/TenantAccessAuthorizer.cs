using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Tenants;

public sealed class TenantAccessAuthorizer(ICurrentAccount currentAccount)
    : ITenantAccessAuthorizer
{
    private const string AssociationAdminRole = "ASSOCIATION_ADMIN";

    public void EnsureTenantAccess(Guid tenantId)
    {
        if (currentAccount.IsSuperAdmin)
        {
            return;
        }

        var isAssociationAdmin = currentAccount.Roles.Contains(
            AssociationAdminRole,
            StringComparer.OrdinalIgnoreCase);
        if (!isAssociationAdmin || currentAccount.TenantId != tenantId)
        {
            throw new ForbiddenException(
                "The authenticated account does not have access to this tenant.");
        }
    }
}
