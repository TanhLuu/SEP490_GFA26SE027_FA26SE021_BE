using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Application.Features.Voting.Queries.ResolveVotingMembership;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Voting.Queries.GetPublishedVotingResults;
public sealed class GetPublishedVotingResultsQueryHandler(ISender sender, IVotingResultStore results, IVotingStore repository) : IRequestHandler<GetPublishedVotingResultsQuery, VotingResults>
{
    public async Task<VotingResults> Handle(GetPublishedVotingResultsQuery message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var id = message.Id;
        var membership = await sender.Send(new ResolveVotingMembershipQuery(tenant, true), ct);
        // Serialize aggregation with open/cast/close so eligibility and ballot totals form one consistent view.
        return await WithVotingReadLockAsync(tenant, id, async session =>
        {
            if (session.Status != VotingSessionStatus.CLOSED || session.ResultVisibility != VotingResultVisibility.PUBLISHED_AFTER_CLOSE || session.PublishedAt is null)
                throw new NotFoundException();
            if (await repository.ParticipationAsync(id, membership, ct)is null)
                throw new ForbiddenException();
            var data = await results.ReadResultsAsync(session.VotingSessionId, ct);
            return VotingResultCalculator.Calculate(session, data.Eligible, data.Counts);
        }, ct);
    }

    private Task<T> WithVotingReadLockAsync<T>(Guid tenant, Guid id, Func<BizConnect.CommunityEvent.Domain.Voting.VotingSession, Task<T>> work, CancellationToken ct) => repository.WithReadLockAsync(tenant, id, entity => work(entity ?? throw new NotFoundException()), ct);
}
