using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Voting.Commands.UpdateVotingSession;
public sealed class UpdateVotingSessionCommandHandler(ICommunityAccessAuthorizer authorizer, IVotingFeatureGate feature, IOutboxStore outbox, IVotingStore repository) : IRequestHandler<UpdateVotingSessionCommand, VotingDto>
{
    public async Task<VotingDto> Handle(UpdateVotingSessionCommand message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var id = message.Id;
        var request = message.Request;
        await RequireManagementAsync(tenant, CommunityPermissions.VOTING_MANAGE, ct);
        return await WithVotingLockAsync(tenant, id, s =>
        {
            VotingSessionRules.Update(s, request.Configuration());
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
