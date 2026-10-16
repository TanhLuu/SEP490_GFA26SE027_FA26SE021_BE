using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Voting.Queries.GetAvailableVotingSessions;

public sealed record GetAvailableVotingSessionsQuery(Guid Tenant, PageRequest Page) : IRequest<PageResult<VotingSummary>>;

public sealed class GetAvailableVotingSessionsQueryHandler(
    IVotingRepository repository,
    VotingAccess access,
    TimeProvider clock) : IRequestHandler<GetAvailableVotingSessionsQuery, PageResult<VotingSummary>>
{
    public async Task<PageResult<VotingSummary>> Handle(GetAvailableVotingSessionsQuery message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var page = message.Page;
        var membership = await access.ParticipantAsync(tenant, ct, historicalRead: true);
        return await repository.ListAsync(tenant, page, membership, clock.GetUtcNow(), ct);
    }
}
