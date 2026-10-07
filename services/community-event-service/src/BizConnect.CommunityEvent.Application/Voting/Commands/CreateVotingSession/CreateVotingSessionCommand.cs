using BizConnect.CommunityEvent.Application.Security;
using BizConnect.CommunityEvent.Domain.Voting;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Voting.Commands.CreateVotingSession;

public sealed record CreateVotingSessionCommand(Guid Tenant, VotingWriteRequest Request) : IRequest<VotingDto>;

public sealed class CreateVotingSessionCommandHandler(
    IVotingRepository repository,
    VotingAccess access,
    ICurrentActor actor,
    TimeProvider clock) : IRequestHandler<CreateVotingSessionCommand, VotingDto>
{
    public async Task<VotingDto> Handle(CreateVotingSessionCommand message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var request = message.Request;
        await access.ManagementAsync(tenant, CommunityPermissions.VOTING_MANAGE, ct);
        var session = VotingSession.Create(tenant, actor.AccountId!.Value, request.Configuration(), clock.GetUtcNow());
        await repository.CreateAsync(session, ct);
        return VotingDto.From(session);
    }
}
