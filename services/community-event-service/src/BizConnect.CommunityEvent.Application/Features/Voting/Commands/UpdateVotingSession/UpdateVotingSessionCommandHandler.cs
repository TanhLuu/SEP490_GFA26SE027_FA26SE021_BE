using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Voting.Commands.UpdateVotingSession;
public sealed class UpdateVotingSessionCommandHandler(ICommunityAccessAuthorizer authorizer, IVotingFeatureGate feature, IOutboxStore outbox, IVotingStore repository, TimeProvider clock) : IRequestHandler<UpdateVotingSessionCommand, VotingDto>
{
    public async Task<VotingDto> Handle(UpdateVotingSessionCommand message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var id = message.Id;
        var request = message.Request;
        await VotingAccess.RequireManagementAsync(authorizer, feature, tenant, CommunityPermissions.VOTING_MANAGE, ct);
        return await VotingAccess.WithLockAsync(repository, outbox, tenant, id, s =>
        {
            VotingSessionRules.Update(s, request.Configuration());
            return Task.FromResult(VotingDto.From(s, clock.GetUtcNow()));
        }, ct);
    }
}
