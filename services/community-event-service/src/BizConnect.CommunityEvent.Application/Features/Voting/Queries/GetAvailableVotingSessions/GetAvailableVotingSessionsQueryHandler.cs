using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Application.Features.Voting.Queries.ResolveVotingMembership;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Voting.Queries.GetAvailableVotingSessions;
public sealed class GetAvailableVotingSessionsQueryHandler(ISender sender, IVotingStore repository, TimeProvider clock) : IRequestHandler<GetAvailableVotingSessionsQuery, PageResult<VotingSummary>>
{
    public async Task<PageResult<VotingSummary>> Handle(GetAvailableVotingSessionsQuery message, CancellationToken ct)
    {
        if (message.View is not (null or "pending" or "voted" or "closed"))
            throw new ArgumentException("Invalid voting view.");
        var tenant = message.Tenant;
        var page = message.Page;
        var membership = await sender.Send(new ResolveVotingMembershipQuery(tenant, message.View != "pending"), ct);
        return await repository.ListAsync(tenant, page, membership, clock.GetUtcNow(), ct, message.View);
    }
}
