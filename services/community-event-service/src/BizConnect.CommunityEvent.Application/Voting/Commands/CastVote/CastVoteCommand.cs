using MediatR;

namespace BizConnect.CommunityEvent.Application.Voting.Commands.CastVote;

public sealed record CastVoteCommand(Guid Tenant, Guid Id, CastVoteRequest Request) : IRequest<VoteReceipt>;

public sealed class CastVoteCommandHandler(
    IVotingRepository repository,
    VotingAccess access,
    TimeProvider clock) : IRequestHandler<CastVoteCommand, VoteReceipt>
{
    public async Task<VoteReceipt> Handle(CastVoteCommand message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var id = message.Id;
        var request = message.Request;
        var membership = await access.ParticipantAsync(tenant, ct);
        return await repository.WithLockedAsync(tenant, id, async s =>
        {
            var now = clock.GetUtcNow();
            await repository.CastAsync(s, membership, request.VotingOptionId, now, ct);
            return new VoteReceipt(true, now);
        }, ct);
    }
}
