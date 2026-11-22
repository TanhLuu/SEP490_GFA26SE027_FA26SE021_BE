using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Events;

namespace BizConnect.CommunityEvent.Application.Features.CheckIn;
public static class CheckInRules
{
    public static void Participant(ICurrentActor actor, Guid tenant)
    {
        if (!actor.IsAuthenticated || actor.AccountId is null)
            throw new UnauthenticatedException();
        if (tenant == Guid.Empty || actor.TenantId != tenant || actor.CompanyId is null || !(actor.Role == "BUSINESS_OWNER" || (actor.Role is "CUSTOM" or "ASSOCIATION_ADMIN" && actor.Permissions.Contains(CommunityPermissions.EVENT_REGISTER))))
            throw new ForbiddenException();
    }

    public static void Staff(ICommunityAccessAuthorizer authorizer, Guid tenant, bool read = false) => authorizer.EnsureTenantPermission(tenant, read ? CommunityPermissions.EVENT_ATTENDANCE_READ : CommunityPermissions.EVENT_CHECKIN);
    public static void Own(ICurrentActor actor, EventRegistration r)
    {
        if (r.AccountId != actor.AccountId || r.CompanyId != actor.CompanyId)
            throw new ForbiddenException();
    }
}
