using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Voting.Queries.GetVotingParticipants;
public sealed class GetVotingParticipantsQueryHandler(IParticipantDirectory names, IVotingStore repository, ICommunityAccessAuthorizer authorizer, IVotingFeatureGate feature) : IRequestHandler<GetVotingParticipantsQuery, PageResult<VotingParticipantView>>
{
    public async Task<PageResult<VotingParticipantView>> Handle(GetVotingParticipantsQuery request, CancellationToken ct)
    {
        await RequireManagementAsync(request.Tenant, CommunityPermissions.VOTING_READ, ct, historicalRead: true);
        if (await repository.FindAsync(request.Tenant, request.Id, ct)is null)
            throw new NotFoundException();
        var result = await repository.ParticipantsAsync(request.Tenant, request.Id, request.Page, request.HasVoted, ct);
        var directory = await names.ReadAsync(request.Tenant, result.Items.Select(x => x.MembershipId).ToArray(), [], ct);
        return new(result.Items.Select(x => new VotingParticipantView(x.MembershipId, x.HasVoted, directory.FirstOrDefault(n => n.MembershipId == x.MembershipId)?.CompanyName ?? "Doanh nghi?p kh?ng c?n trong danh b?")).ToArray(), result.TotalCount, result.Page, result.PageSize);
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
}
