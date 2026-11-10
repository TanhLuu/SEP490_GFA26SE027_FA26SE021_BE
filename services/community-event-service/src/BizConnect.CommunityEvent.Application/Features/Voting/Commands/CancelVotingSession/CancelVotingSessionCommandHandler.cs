using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Voting.Commands.CancelVotingSession;
public sealed class CancelVotingSessionCommandHandler(ICommunityAccessAuthorizer authorizer, IVotingFeatureGate feature, IOutboxStore outbox, IVotingStore repository) : IRequestHandler<CancelVotingSessionCommand, VotingDto>
{
    public async Task<VotingDto> Handle(CancelVotingSessionCommand message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var id = message.Id;
        await VotingAccess.RequireManagementAsync(authorizer, feature, tenant, CommunityPermissions.VOTING_MANAGE, ct);
        return await VotingAccess.WithLockAsync(repository, outbox, tenant, id, s =>
        {
            VotingSessionRules.Cancel(s);
            return Task.FromResult(VotingDto.From(s));
        }, ct);
    }
}
