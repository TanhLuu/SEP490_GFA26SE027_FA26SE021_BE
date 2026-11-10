using BizConnect.CommunityEvent.Application.Features.Voting.Commands.RecordBallot;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Application.Features.Voting.Queries.ResolveVotingMembership;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Voting.Commands.CastVote;
public sealed class CastVoteCommandHandler(ISender sender, TimeProvider clock, IOutboxStore outbox, IVotingStore repository) : IRequestHandler<CastVoteCommand, VoteReceipt>
{
    public async Task<VoteReceipt> Handle(CastVoteCommand message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var id = message.Id;
        var request = message.Request;
        var membership = await sender.Send(new ResolveVotingMembershipQuery(tenant), ct);
        return await VotingAccess.WithLockAsync(repository, outbox, tenant, id, async s =>
        {
            var now = clock.GetUtcNow();
            await sender.Send(new RecordBallotCommand(s, membership, request.VotingOptionId, now), ct);
            return new VoteReceipt(true, now);
        }, ct);
    }
}
