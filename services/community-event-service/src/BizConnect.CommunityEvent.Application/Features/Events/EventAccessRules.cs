using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Events;

namespace BizConnect.CommunityEvent.Application.Features.Events;
public static class EventAccessRules
{
    public static void EnsureEligible(Event e, EventParticipantContext context)
    {
        if (e.TenantId != context.TenantId)
            throw new ForbiddenException();
        if (!context.CompanyUsable)
            throw new ForbiddenException(EventCodes.CompanyUnavailable);
        if (e.Visibility == ContentVisibility.MEMBERS_ONLY && (!context.MembershipActive || context.MembershipId is null))
            throw new ForbiddenException(EventCodes.MembersOnly);
    }

    /// <summary>A public event is only shown to everyone: a new registration always needs an active membership. Those
    /// who already hold a seat keep it, so viewing and check-in use <see cref="EnsureEligible"/>.</summary>
    public static void EnsureCanRegister(Event e, EventParticipantContext context)
    {
        EnsureEligible(e, context);
        if (!context.MembershipActive || context.MembershipId is null)
            throw new ForbiddenException(EventCodes.MembersOnly);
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
