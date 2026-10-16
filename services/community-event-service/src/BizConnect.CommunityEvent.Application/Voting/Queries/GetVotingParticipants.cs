using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Security;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Voting.Queries;

public sealed record GetVotingParticipantsQuery(Guid Tenant, Guid Id, PageRequest Page, bool? HasVoted) : IRequest<PageResult<VotingParticipant>>;
public sealed class GetVotingParticipantsQueryHandler(IVotingRepository repository, VotingAccess access)
    : IRequestHandler<GetVotingParticipantsQuery, PageResult<VotingParticipant>>
{
    public async Task<PageResult<VotingParticipant>> Handle(GetVotingParticipantsQuery request, CancellationToken ct)
    {
        await access.ManagementAsync(request.Tenant, CommunityPermissions.VOTING_READ, ct, historicalRead: true);
        if (await repository.FindAsync(request.Tenant, request.Id, ct) is null) throw new NotFoundException();
        return await repository.ParticipantsAsync(request.Tenant, request.Id, request.Page, request.HasVoted, ct);
    }
}
