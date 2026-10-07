using BizConnect.CommunityEvent.Application.Common;

namespace BizConnect.CommunityEvent.Application.Security;

public interface ICommunityAccessAuthorizer
{
    void EnsureTenantPermission(Guid tenantId, string permissionCode, Guid? unitId = null);
}

public sealed class CommunityAccessAuthorizer(ICurrentActor actor) : ICommunityAccessAuthorizer
{
    public void EnsureTenantPermission(Guid tenantId, string permissionCode, Guid? unitId = null)
    {
        if (!actor.IsAuthenticated || actor.AccountId is null)
            throw new UnauthenticatedException();
        if (tenantId == Guid.Empty || actor.TenantId != tenantId || unitId == Guid.Empty ||
            !CommunityPermissions.All.Contains(permissionCode))
            throw new ForbiddenException();

        if (actor.Role == "ASSOCIATION_ADMIN" && CommunityPermissions.AdminBaseline.Contains(permissionCode))
            return;
        if (actor.Role == "CUSTOM" && actor.Permissions.Contains(permissionCode) &&
            (actor.Scope == "TENANT" || (actor.Scope == "UNIT" && unitId is not null && actor.UnitId == unitId)))
            return;
        throw new ForbiddenException();
    }
}
