using BizConnect.CommunityEvent.Domain;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Voting.Queries.GetPublishedVotingResults;

public sealed record GetPublishedVotingResultsQuery(Guid Tenant, Guid Id) : IRequest<VotingResults>;

public sealed class GetPublishedVotingResultsQueryHandler(
    IVotingRepository repository,
    VotingAccess access) : IRequestHandler<GetPublishedVotingResultsQuery, VotingResults>
{
    public async Task<VotingResults> Handle(GetPublishedVotingResultsQuery message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var id = message.Id;
        var membership = await access.ParticipantAsync(tenant, ct, historicalRead: true);
        // Serialize aggregation with open/cast/close so eligibility and ballot totals form one consistent view.
        return await repository.WithReadLockAsync(tenant, id, async session =>
        {
            if (session.Status != VotingSessionStatus.CLOSED || session.ResultVisibility != VotingResultVisibility.PUBLISHED_AFTER_CLOSE || session.PublishedAt is null)
                throw new NotFoundException();
            if (await repository.ParticipationAsync(id, membership, ct) is null) throw new ForbiddenException();
            return await repository.ResultsAsync(session, ct);
        }, ct);
    }
}
