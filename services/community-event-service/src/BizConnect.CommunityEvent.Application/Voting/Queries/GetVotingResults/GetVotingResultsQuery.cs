using BizConnect.CommunityEvent.Application.Security;
using BizConnect.CommunityEvent.Domain.Voting;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Voting.Queries.GetVotingResults;

public sealed record GetVotingResultsQuery(Guid Tenant, Guid Id) : IRequest<VotingResults>;

public sealed class GetVotingResultsQueryHandler(
    IVotingRepository repository,
    VotingAccess access) : IRequestHandler<GetVotingResultsQuery, VotingResults>
{
    public async Task<VotingResults> Handle(GetVotingResultsQuery message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var id = message.Id;
        await access.ManagementAsync(tenant, CommunityPermissions.VOTING_READ, ct, historicalRead: true);
        // Serialize aggregation with open/cast/close so eligibility and ballot totals form one consistent view.
        return await repository.WithReadLockAsync(tenant, id, session => repository.ResultsAsync(session, ct), ct);
    }
}
