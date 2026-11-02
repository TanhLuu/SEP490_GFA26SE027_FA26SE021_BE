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
        await RequireManagementAsync(tenant, CommunityPermissions.VOTING_MANAGE, ct);
        var draft = await repository.FindAsync(tenant, id, ct) ?? throw new NotFoundException();
        VotingSessionRules.EnsureCanOpen(draft);
        // Transient comparison detects an edit during the external call without adding a schema column.
        var original = JsonSerializer.Serialize(VotingDto.From(draft));
        var resolved = await eligibility.ResolveEligibleMembershipsAsync(tenant, request, ct);
        if (resolved is null || resolved.Any(id => id == Guid.Empty))
            throw new ExternalDependencyUnavailableException();
        var memberships = resolved.Distinct().ToArray();
        return await WithVotingLockAsync(tenant, id, s =>
        {
            VotingSessionRules.EnsureCanOpen(s);
            if (original != JsonSerializer.Serialize(VotingDto.From(s)))
                throw new ConflictException();
            var snapshot = VotingSessionRules.Open(s, memberships, clock.GetUtcNow());
            repository.AddSnapshot(snapshot, snapshot.Select(e => VoteParticipationRules.Create(e.VoteEligibilityId)).ToArray());
            return Task.FromResult(VotingDto.From(s));
        }, ct);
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

    private Task<T> WithVotingLockAsync<T>(Guid tenant, Guid id, Func<BizConnect.CommunityEvent.Domain.Voting.VotingSession, Task<T>> work, CancellationToken ct) => repository.WithLockedAsync(tenant, id, async entity =>
    {
        var session = entity ?? throw new NotFoundException();
        var previousStatus = session.Status;
        var previousPublication = session.PublishedAt;
        var result = await work(session);
        if (previousStatus == VotingSessionStatus.DRAFT && session.Status == VotingSessionStatus.OPEN || previousPublication is null && session.PublishedAt is not null)
            outbox.Append(CommunityLifecycleMessages.Voting(session, session.PublishedAt is not null, session.PublishedAt ?? session.EligibilitySnapshottedAt!.Value));
        return result;
    }, ct);
}
