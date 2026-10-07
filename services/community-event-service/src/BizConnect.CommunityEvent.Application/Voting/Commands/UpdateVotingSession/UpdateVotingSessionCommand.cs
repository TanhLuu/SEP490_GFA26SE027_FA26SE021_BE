using BizConnect.CommunityEvent.Application.Security;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Voting.Commands.UpdateVotingSession;

public sealed record UpdateVotingSessionCommand(Guid Tenant, Guid Id, VotingWriteRequest Request) : IRequest<VotingDto>;

public sealed class UpdateVotingSessionCommandHandler(
    IVotingRepository repository,
    VotingAccess access) : IRequestHandler<UpdateVotingSessionCommand, VotingDto>
{
    public async Task<VotingDto> Handle(UpdateVotingSessionCommand message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var id = message.Id;
        var request = message.Request;
        await access.ManagementAsync(tenant, CommunityPermissions.VOTING_MANAGE, ct);
        return await repository.WithLockedAsync(tenant, id, s =>
        {
            s.Update(request.Configuration());
            return Task.FromResult(VotingDto.From(s));
        }, ct);
    }
}
