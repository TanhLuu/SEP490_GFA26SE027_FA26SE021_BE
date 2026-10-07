using BizConnect.CommunityEvent.Application.Security;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Voting.Commands.CloseVotingSession;

public sealed record CloseVotingSessionCommand(Guid Tenant, Guid Id) : IRequest<VotingDto>;

public sealed class CloseVotingSessionCommandHandler(
    IVotingRepository repository,
    VotingAccess access,
    TimeProvider clock) : IRequestHandler<CloseVotingSessionCommand, VotingDto>
{
    public async Task<VotingDto> Handle(CloseVotingSessionCommand message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var id = message.Id;
        await access.ManagementAsync(tenant, CommunityPermissions.VOTING_MANAGE, ct);
        return await repository.WithLockedAsync(tenant, id, s =>
        {
            s.Close(clock.GetUtcNow());
            return Task.FromResult(VotingDto.From(s));
        }, ct);
    }
}
