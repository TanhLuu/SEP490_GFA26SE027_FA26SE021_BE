using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Security;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Voting.Queries.GetVotingSession;

public sealed record GetVotingSessionQuery(Guid Tenant, Guid Id) : IRequest<VotingDto>;

public sealed class GetVotingSessionQueryHandler(
    IVotingRepository repository,
    VotingAccess access) : IRequestHandler<GetVotingSessionQuery, VotingDto>
{
    public async Task<VotingDto> Handle(GetVotingSessionQuery message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var id = message.Id;
        await access.ManagementAsync(tenant, CommunityPermissions.VOTING_READ, ct, historicalRead: true);
        return VotingDto.From(await repository.FindAsync(tenant, id, ct) ?? throw new NotFoundException());
    }
}
