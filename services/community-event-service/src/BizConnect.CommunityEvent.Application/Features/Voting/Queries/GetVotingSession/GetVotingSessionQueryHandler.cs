using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Voting.Queries.GetVotingSession;
public sealed class GetVotingSessionQueryHandler(IVotingStore repository, ICommunityAccessAuthorizer authorizer, IVotingFeatureGate feature) : IRequestHandler<GetVotingSessionQuery, VotingDto>
{
    public async Task<VotingDto> Handle(GetVotingSessionQuery message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var id = message.Id;
        await RequireManagementAsync(tenant, CommunityPermissions.VOTING_READ, ct, historicalRead: true);
        return VotingDto.From(await repository.FindAsync(tenant, id, ct) ?? throw new NotFoundException());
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
