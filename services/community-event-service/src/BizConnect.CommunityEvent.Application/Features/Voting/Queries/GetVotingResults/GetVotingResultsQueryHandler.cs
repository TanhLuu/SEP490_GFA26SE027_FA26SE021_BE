using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Voting.Queries.GetVotingResults;
public sealed class GetVotingResultsQueryHandler(IVotingResultStore results, ICommunityAccessAuthorizer authorizer, IVotingFeatureGate feature, IVotingStore repository) : IRequestHandler<GetVotingResultsQuery, VotingResults>
{
    public async Task<VotingResults> Handle(GetVotingResultsQuery message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var id = message.Id;
        await RequireManagementAsync(tenant, CommunityPermissions.VOTING_READ, ct, historicalRead: true);
        // Serialize aggregation with open/cast/close so eligibility and ballot totals form one consistent view.
        return await WithVotingReadLockAsync(tenant, id, async session =>
        {
            var data = await results.ReadResultsAsync(session.VotingSessionId, ct);
            return VotingResultCalculator.Calculate(session, data.Eligible, data.Counts);
        }, ct);
    }

    private async Task RequireManagementAsync(Guid tenantId, string permission, CancellationToken ct, bool historicalRead = false)
    {
        // No unit ownership exists in the canonical schema: never pass a caller-provided unit.
        authorizer.EnsureTenantPermission(tenantId, permission);
        if (!historicalRead)
            await RequireVotingEnabledAsync(tenantId, ct);
    }

    private async Task RequireVotingEnabledAsync(Guid tenantId, CancellationToken ct)
    {
        if (!await feature.IsEnabledAsync(tenantId, ct))
            throw new ForbiddenException();
    }

    private Task<T> WithVotingReadLockAsync<T>(Guid tenant, Guid id, Func<BizConnect.CommunityEvent.Domain.Voting.VotingSession, Task<T>> work, CancellationToken ct) => repository.WithReadLockAsync(tenant, id, entity => work(entity ?? throw new NotFoundException()), ct);
}
