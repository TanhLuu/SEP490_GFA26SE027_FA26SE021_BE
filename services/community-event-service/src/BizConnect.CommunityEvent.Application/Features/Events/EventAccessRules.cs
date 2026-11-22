using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Events;

namespace BizConnect.CommunityEvent.Application.Features.Events;
public static class EventAccessRules
{
    public static void EnsureEligible(Event e, EventParticipantContext context)
    {
        if (e.TenantId != context.TenantId || !context.CompanyUsable || (e.Visibility == ContentVisibility.MEMBERS_ONLY && (!context.MembershipActive || context.MembershipId is null)))
            throw new ForbiddenException();
    }

    public static void Manage(ICommunityAccessAuthorizer authorizer, Guid tenant, bool read = false) => authorizer.EnsureTenantPermission(tenant, read ? CommunityPermissions.EVENT_READ : CommunityPermissions.EVENT_MANAGE);
    public static bool CanReadManagement(ICommunityAccessAuthorizer authorizer, Guid tenant)
    {
        try
        {
            Manage(authorizer, tenant, true);
            return true;
        }
        catch (ForbiddenException)
        {
            return false;
        }
    }
}
