using BizConnect.CommunityEvent.Application.Common;

namespace BizConnect.CommunityEvent.Application.Security;

public interface ICommunityAccessAuthorizer
{
    void EnsureTenantPermission(Guid tenantId, string permissionCode);
}

public sealed class CommunityAccessAuthorizer(ICurrentActor actor) : ICommunityAccessAuthorizer
{
    public void EnsureTenantPermission(Guid tenantId, string permissionCode)
    {
        if (!actor.IsAuthenticated || actor.AccountId is null)
            throw new UnauthenticatedException();
        if (tenantId == Guid.Empty || actor.TenantId != tenantId ||
            !CommunityPermissions.All.Contains(permissionCode))
            throw new ForbiddenException();

        if (actor.Role == "ASSOCIATION_ADMIN" && CommunityPermissions.AdminBaseline.Contains(permissionCode))
            return;
        if (actor.Role == "CUSTOM" && actor.Permissions.Contains(permissionCode) && actor.Scope == "TENANT")
            return;
        throw new ForbiddenException();
    }
}
