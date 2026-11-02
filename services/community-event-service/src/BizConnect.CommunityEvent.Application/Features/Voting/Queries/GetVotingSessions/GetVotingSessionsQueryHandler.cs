using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Voting.Queries.GetVotingSessions;
public sealed class GetVotingSessionsQueryHandler(IVotingStore repository, TimeProvider clock, ICommunityAccessAuthorizer authorizer, IVotingFeatureGate feature) : IRequestHandler<GetVotingSessionsQuery, PageResult<VotingSummary>>
{
    public async Task<PageResult<VotingSummary>> Handle(GetVotingSessionsQuery message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var page = message.Page;
        await RequireManagementAsync(tenant, CommunityPermissions.VOTING_READ, ct, historicalRead: true);
        if ((message.Status is not null && !EnumText.IsDefined<VotingSessionStatus>(message.Status)))
            throw new ArgumentException("Invalid voting status.");
        return await repository.ListAsync(tenant, page, null, clock.GetUtcNow(), ct, status: message.Status);
    }

    private async Task RequireManagementAsync(Guid tenantId, string permission, CancellationToken ct, bool historicalRead = false)
    {
        // No unit ownership exists in the canonical schema: never pass a caller-provided unit.
        authorizer.EnsureTenantPermission(tenantId, permission);
        if (!historicalRead)
            await RequireVotingEnabledAsync(tenantId, ct);
    }

    private async Task RequireVotingEnabledAsync(Guid tenantId, CancellationToken ct)
    {
        if (!await feature.IsEnabledAsync(tenantId, ct))
            throw new ForbiddenException();
    }
}
