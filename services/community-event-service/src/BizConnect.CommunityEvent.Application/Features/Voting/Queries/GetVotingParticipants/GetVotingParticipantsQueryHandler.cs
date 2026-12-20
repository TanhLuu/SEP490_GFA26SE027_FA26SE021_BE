using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Voting.Queries.GetVotingParticipants;
public sealed class GetVotingParticipantsQueryHandler(IParticipantDirectory names, IVotingStore repository, ICommunityAccessAuthorizer authorizer, IVotingFeatureGate feature) : IRequestHandler<GetVotingParticipantsQuery, PageResult<VotingParticipantView>>
{
    public async Task<PageResult<VotingParticipantView>> Handle(GetVotingParticipantsQuery request, CancellationToken ct)
    {
        await VotingAccess.RequireManagementAsync(authorizer, feature, request.Tenant, CommunityPermissions.VOTING_READ, ct, requireFeature: false);
        if (await repository.FindAsync(request.Tenant, request.Id, ct)is null)
            throw new NotFoundException();
        var result = await repository.ParticipantsAsync(request.Tenant, request.Id, request.Page, request.HasVoted, ct);
        var directory = await names.ReadAsync(request.Tenant, result.Items.Select(x => x.MembershipId).ToArray(), [], ct);
        return new(result.Items.Select(x => new VotingParticipantView(x.MembershipId, x.HasVoted, directory.FirstOrDefault(n => n.MembershipId == x.MembershipId)?.CompanyName ?? "Doanh nghi?p kh?ng c?n trong danh b?")).ToArray(), result.TotalCount, result.Page, result.PageSize);
    }
}
