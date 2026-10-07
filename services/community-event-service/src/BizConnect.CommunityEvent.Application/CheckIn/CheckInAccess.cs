using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Security;
using BizConnect.CommunityEvent.Domain.Events;

namespace BizConnect.CommunityEvent.Application.CheckIn;

public sealed class CheckInAccess(ICurrentActor actor, ICommunityAccessAuthorizer authorizer)
{
    public void Staff(Guid tenant, bool read = false) => authorizer.EnsureTenantPermission(tenant,
        read ? CommunityPermissions.EVENT_ATTENDANCE_READ : CommunityPermissions.EVENT_CHECKIN);
    public bool IsStaff(Guid tenant)
    {
        try { Staff(tenant); return true; } catch (ForbiddenException) { return false; }
    }
    public void Participant(Guid tenant)
    {
        if (!actor.IsAuthenticated || actor.AccountId is null) throw new UnauthenticatedException();
        if (tenant == Guid.Empty || actor.TenantId != tenant || actor.CompanyId is null ||
            !(actor.Role == "BUSINESS_OWNER" || (actor.Role is "CUSTOM" or "ASSOCIATION_ADMIN" && actor.Permissions.Contains(CommunityPermissions.EVENT_REGISTER))))
            throw new ForbiddenException();
    }
    public void Own(EventRegistration r)
    {
        if (r.AccountId != actor.AccountId || r.CompanyId != actor.CompanyId) throw new ForbiddenException();
    }
}
