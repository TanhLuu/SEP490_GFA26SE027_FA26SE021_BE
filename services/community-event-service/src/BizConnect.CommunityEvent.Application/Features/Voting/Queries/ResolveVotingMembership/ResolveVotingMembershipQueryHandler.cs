using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Voting.Queries.ResolveVotingMembership;
public sealed class ResolveVotingMembershipQueryHandler(ICurrentActor actor, IVotingFeatureGate feature, IVotingMembershipResolver membership) : IRequestHandler<ResolveVotingMembershipQuery, Guid>
{
    public async Task<Guid> Handle(ResolveVotingMembershipQuery request, CancellationToken ct)
    {
        var tenantId = request.TenantId;
        var historicalRead = request.HistoricalRead;
        if (!actor.IsAuthenticated || actor.AccountId is null)
            throw new UnauthenticatedException();
        if (tenantId == Guid.Empty || actor.TenantId != tenantId)
            throw new ForbiddenException();
        if (actor.CompanyId is null || actor.Role != "BUSINESS_OWNER")
            throw new ForbiddenException(VotingCodes.RoleNotAllowed);
        if (!historicalRead)
            await VotingAccess.RequireEnabledAsync(feature, tenantId, ct);
        var identity = await membership.ResolveAsync(tenantId, actor.AccountId.Value, actor.CompanyId.Value, ct);
        if (identity is null)
            throw new ForbiddenException(VotingCodes.MembershipRequired);
        if (identity.TenantId != tenantId || identity.AccountId != actor.AccountId || identity.CompanyId != actor.CompanyId || identity.MembershipId == Guid.Empty)
            throw new ExternalDependencyUnavailableException();
        return identity.MembershipId;
    }
}
