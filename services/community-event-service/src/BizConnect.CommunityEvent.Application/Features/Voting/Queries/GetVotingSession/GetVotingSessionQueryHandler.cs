using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Voting.Queries.GetVotingSession;
public sealed class GetVotingSessionQueryHandler(IVotingStore repository, ICommunityAccessAuthorizer authorizer, IVotingFeatureGate feature, TimeProvider clock) : IRequestHandler<GetVotingSessionQuery, VotingDto>
{
    public async Task<VotingDto> Handle(GetVotingSessionQuery message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var id = message.Id;
        await VotingAccess.RequireManagementAsync(authorizer, feature, tenant, CommunityPermissions.VOTING_READ, ct, requireFeature: false);
        return VotingDto.From(await repository.FindAsync(tenant, id, ct) ?? throw new NotFoundException(), clock.GetUtcNow());
    }
}
