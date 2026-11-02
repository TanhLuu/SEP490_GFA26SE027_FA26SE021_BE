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
        return await WithVotingLockAsync(tenant, id, async s =>
        {
            var now = clock.GetUtcNow();
            await sender.Send(new RecordBallotCommand(s, membership, request.VotingOptionId, now), ct);
            return new VoteReceipt(true, now);
        }, ct);
    }

    private Task<T> WithVotingLockAsync<T>(Guid tenant, Guid id, Func<BizConnect.CommunityEvent.Domain.Voting.VotingSession, Task<T>> work, CancellationToken ct) => repository.WithLockedAsync(tenant, id, async entity =>
    {
        var session = entity ?? throw new NotFoundException();
        var previousStatus = session.Status;
        var previousPublication = session.PublishedAt;
        var result = await work(session);
        if (previousStatus == VotingSessionStatus.DRAFT && session.Status == VotingSessionStatus.OPEN || previousPublication is null && session.PublishedAt is not null)
            outbox.Append(CommunityLifecycleMessages.Voting(session, session.PublishedAt is not null, session.PublishedAt ?? session.EligibilitySnapshottedAt!.Value));
        return result;
    }, ct);
}
