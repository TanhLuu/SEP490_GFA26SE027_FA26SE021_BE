using BizConnect.CommunityEvent.Application.Security;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Voting.Commands.CancelVotingSession;

public sealed record CancelVotingSessionCommand(Guid Tenant, Guid Id) : IRequest<VotingDto>;

public sealed class CancelVotingSessionCommandHandler(
    IVotingRepository repository,
    VotingAccess access) : IRequestHandler<CancelVotingSessionCommand, VotingDto>
{
    public async Task<VotingDto> Handle(CancelVotingSessionCommand message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var id = message.Id;
        await access.ManagementAsync(tenant, CommunityPermissions.VOTING_MANAGE, ct);
        return await repository.WithLockedAsync(tenant, id, s =>
        {
            s.Cancel();
            return Task.FromResult(VotingDto.From(s));
        }, ct);
    }
}
