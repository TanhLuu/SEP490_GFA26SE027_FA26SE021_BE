using BizConnect.CommunityEvent.Application.Security;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Voting.Commands.PublishVotingResults;

public sealed record PublishVotingResultsCommand(Guid Tenant, Guid Id) : IRequest<VotingDto>;

public sealed class PublishVotingResultsCommandHandler(
    IVotingRepository repository,
    VotingAccess access,
    TimeProvider clock) : IRequestHandler<PublishVotingResultsCommand, VotingDto>
{
    public async Task<VotingDto> Handle(PublishVotingResultsCommand message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var id = message.Id;
        await access.ManagementAsync(tenant, CommunityPermissions.VOTING_MANAGE, ct);
        return await repository.WithLockedAsync(tenant, id, s =>
        {
            s.Publish(clock.GetUtcNow());
            return Task.FromResult(VotingDto.From(s));
        }, ct);
    }
}
