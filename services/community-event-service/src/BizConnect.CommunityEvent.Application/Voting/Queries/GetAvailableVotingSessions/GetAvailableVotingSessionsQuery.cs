using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Voting.Queries.GetAvailableVotingSessions;

public sealed record GetAvailableVotingSessionsQuery(Guid Tenant, PageRequest Page, string? View = null) : IRequest<PageResult<VotingSummary>>;

public sealed class GetAvailableVotingSessionsQueryHandler(
    IVotingRepository repository,
    VotingAccess access,
    TimeProvider clock) : IRequestHandler<GetAvailableVotingSessionsQuery, PageResult<VotingSummary>>
{
    public async Task<PageResult<VotingSummary>> Handle(GetAvailableVotingSessionsQuery message, CancellationToken ct)
    {
        if (message.View is not (null or "pending" or "voted" or "closed")) throw new ArgumentException("Invalid voting view.");
        var tenant = message.Tenant;
        var page = message.Page;
        var membership = await access.ParticipantAsync(tenant, ct, historicalRead: message.View != "pending");
        return await repository.ListAsync(tenant, page, membership, clock.GetUtcNow(), ct, message.View);
    }
}
