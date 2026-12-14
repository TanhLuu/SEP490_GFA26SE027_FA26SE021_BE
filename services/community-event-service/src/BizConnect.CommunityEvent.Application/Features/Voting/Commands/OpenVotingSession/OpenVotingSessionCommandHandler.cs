using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using System.Text.Json;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Voting.Commands.OpenVotingSession;
public sealed class OpenVotingSessionCommandHandler(IVotingStore repository, IVotingEligibilityProvider eligibility, TimeProvider clock, ICommunityAccessAuthorizer authorizer, IVotingFeatureGate feature, IOutboxStore outbox) : IRequestHandler<OpenVotingSessionCommand, VotingDto>
{
    public async Task<VotingDto> Handle(OpenVotingSessionCommand message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var id = message.Id;
        var request = message.Request;
        await VotingAccess.RequireManagementAsync(authorizer, feature, tenant, CommunityPermissions.VOTING_MANAGE, ct);
        var draft = await repository.FindAsync(tenant, id, ct) ?? throw new NotFoundException();
        VotingSessionRules.EnsureCanOpen(draft);
        // Transient comparison detects an edit during the external call without adding a schema column.
        var original = JsonSerializer.Serialize(VotingDto.From(draft));
        // Opened ahead of its start, the voter list is taken at the start time by the lifecycle sweep.
        Guid[]? memberships = null;
        if (clock.GetUtcNow() >= draft.OpensAt)
        {
            var resolved = await eligibility.ResolveEligibleMembershipsAsync(tenant, request, ct);
            if (resolved is null || resolved.Any(id => id == Guid.Empty))
                throw new ExternalDependencyUnavailableException();
            memberships = resolved.Distinct().ToArray();
        }
        return await VotingAccess.WithLockAsync(repository, outbox, tenant, id, s =>
        {
            VotingSessionRules.EnsureCanOpen(s);
            if (original != JsonSerializer.Serialize(VotingDto.From(s)))
                throw new ConflictException();
            // If the start passes while opening ahead of it, the sweep takes the list moments later.
            var snapshot = VotingSessionRules.Open(s, memberships, clock.GetUtcNow());
            if (snapshot.Count > 0)
                repository.AddSnapshot(snapshot, snapshot.Select(e => VoteParticipationRules.Create(e.VoteEligibilityId)).ToArray());
            return Task.FromResult(VotingDto.From(s));
        }, ct);
    }
}
