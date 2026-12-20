using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Voting;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Voting.Commands.CreateVotingSession;
public sealed class CreateVotingSessionCommandHandler(IVotingStore repository, ICurrentActor actor, TimeProvider clock, ICommunityAccessAuthorizer authorizer, IVotingFeatureGate feature) : IRequestHandler<CreateVotingSessionCommand, VotingDto>
{
    public async Task<VotingDto> Handle(CreateVotingSessionCommand message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var request = message.Request;
        await VotingAccess.RequireManagementAsync(authorizer, feature, tenant, CommunityPermissions.VOTING_MANAGE, ct);
        var now = clock.GetUtcNow();
        var session = VotingSessionRules.Create(tenant, actor.AccountId!.Value, request.Configuration(), now);
        await repository.CreateAsync(session, ct);
        return VotingDto.From(session, now);
    }
}
