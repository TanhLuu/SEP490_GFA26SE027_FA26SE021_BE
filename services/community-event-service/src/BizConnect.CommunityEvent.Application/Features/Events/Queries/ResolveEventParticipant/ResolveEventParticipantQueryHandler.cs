using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.PromoteEventWaitlist;
using BizConnect.CommunityEvent.Domain.CheckIn;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Events.Queries.ResolveEventParticipant;
public sealed class ResolveEventParticipantQueryHandler(ICurrentActor actor, IEventParticipantBoundary boundary) : IRequestHandler<ResolveEventParticipantQuery, EventParticipantContext>
{
    public async Task<EventParticipantContext> Handle(ResolveEventParticipantQuery request, CancellationToken ct)
    {
        var tenant = request.Tenant;
        if (!actor.IsAuthenticated || actor.AccountId is null)
            throw new UnauthenticatedException();
        if (tenant == Guid.Empty || actor.TenantId != tenant || actor.CompanyId is null || !(actor.Role == "BUSINESS_OWNER" || (actor.Role is "CUSTOM" or "ASSOCIATION_ADMIN" && actor.Permissions.Contains(CommunityPermissions.EVENT_REGISTER))))
            throw new ForbiddenException();
        var context = await boundary.ResolveAsync(tenant, actor.AccountId.Value, actor.CompanyId.Value, ct);
        if (context is null || context.TenantId != tenant || context.AccountId != actor.AccountId || context.CompanyId != actor.CompanyId || context.MembershipId == Guid.Empty || (context.MembershipActive && context.MembershipId is null))
            throw new ExternalDependencyUnavailableException();
        if (!context.CompanyUsable)
            throw new ForbiddenException();
        return context;
    }
}
