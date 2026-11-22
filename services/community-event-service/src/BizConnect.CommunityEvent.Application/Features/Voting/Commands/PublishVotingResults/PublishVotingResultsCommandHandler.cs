using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Voting.Commands.PublishVotingResults;
public sealed class PublishVotingResultsCommandHandler(TimeProvider clock, ICommunityAccessAuthorizer authorizer, IVotingFeatureGate feature, IOutboxStore outbox, IVotingStore repository) : IRequestHandler<PublishVotingResultsCommand, VotingDto>
{
    public async Task<VotingDto> Handle(PublishVotingResultsCommand message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var id = message.Id;
        await VotingAccess.RequireManagementAsync(authorizer, feature, tenant, CommunityPermissions.VOTING_MANAGE, ct);
        return await VotingAccess.WithLockAsync(repository, outbox, tenant, id, s =>
        {
            VotingSessionRules.Publish(s, clock.GetUtcNow());
            return Task.FromResult(VotingDto.From(s));
        }, ct);
    }
}
