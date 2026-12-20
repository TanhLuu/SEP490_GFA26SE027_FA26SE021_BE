using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Voting.Queries.GetVotingSessions;
public sealed class GetVotingSessionsQueryHandler(IVotingStore repository, TimeProvider clock, ICommunityAccessAuthorizer authorizer, IVotingFeatureGate feature) : IRequestHandler<GetVotingSessionsQuery, PageResult<VotingSummary>>
{
    public async Task<PageResult<VotingSummary>> Handle(GetVotingSessionsQuery message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var page = message.Page;
        await VotingAccess.RequireManagementAsync(authorizer, feature, tenant, CommunityPermissions.VOTING_READ, ct, requireFeature: false);
        if ((message.Status is not null && !EnumText.IsDefined<VotingSessionStatus>(message.Status)))
            throw new ArgumentException("Invalid voting status.");
        return await repository.ListAsync(tenant, page, null, clock.GetUtcNow(), ct, status: message.Status);
    }
}
