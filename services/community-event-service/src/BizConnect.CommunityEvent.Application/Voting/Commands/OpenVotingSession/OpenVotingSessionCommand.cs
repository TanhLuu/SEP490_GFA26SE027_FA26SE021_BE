using System.Text.Json;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Security;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Voting.Commands.OpenVotingSession;

public sealed record OpenVotingSessionCommand(Guid Tenant, Guid Id, VotingEligibilityRequest Request) : IRequest<VotingDto>;

public sealed class OpenVotingSessionCommandHandler(
    IVotingRepository repository,
    VotingAccess access,
    IVotingEligibilityProvider eligibility,
    TimeProvider clock) : IRequestHandler<OpenVotingSessionCommand, VotingDto>
{
    public async Task<VotingDto> Handle(OpenVotingSessionCommand message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var id = message.Id;
        var request = message.Request;
        await access.ManagementAsync(tenant, CommunityPermissions.VOTING_MANAGE, ct);
        var draft = await repository.FindAsync(tenant, id, ct) ?? throw new NotFoundException();
        draft.EnsureCanOpen();
        // Transient comparison detects an edit during the external call without adding a schema column.
        var original = JsonSerializer.Serialize(VotingDto.From(draft));
        var resolved = await eligibility.ResolveEligibleMembershipsAsync(tenant, request.ValidatedCopy(), ct);
        if (resolved is null || resolved.Any(id => id == Guid.Empty)) throw new ExternalDependencyUnavailableException();
        var memberships = resolved.Distinct().ToArray();
        return await repository.WithLockedAsync(tenant, id, s =>
        {
            s.EnsureCanOpen();
            if (original != JsonSerializer.Serialize(VotingDto.From(s))) throw new ConflictException();
            repository.AddSnapshot(s.Open(memberships, clock.GetUtcNow()));
            return Task.FromResult(VotingDto.From(s));
        }, ct);
    }
}
