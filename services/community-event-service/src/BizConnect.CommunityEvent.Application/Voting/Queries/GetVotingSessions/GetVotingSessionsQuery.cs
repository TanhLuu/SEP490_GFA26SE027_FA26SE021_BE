using BizConnect.CommunityEvent.Domain;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Security;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Voting.Queries.GetVotingSessions;

public sealed record GetVotingSessionsQuery(Guid Tenant, PageRequest Page, string? Status = null) : IRequest<PageResult<VotingSummary>>;

public sealed class GetVotingSessionsQueryHandler(
    IVotingRepository repository,
    VotingAccess access,
    TimeProvider clock) : IRequestHandler<GetVotingSessionsQuery, PageResult<VotingSummary>>
{
    public async Task<PageResult<VotingSummary>> Handle(GetVotingSessionsQuery message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var page = message.Page;
        await access.ManagementAsync(tenant, CommunityPermissions.VOTING_READ, ct, historicalRead: true);
        if ((message.Status is not null && !EnumText.IsDefined<VotingSessionStatus>(message.Status))) throw new ArgumentException("Invalid voting status.");
        return await repository.ListAsync(tenant, page, null, clock.GetUtcNow(), ct, status: message.Status);
    }
}
