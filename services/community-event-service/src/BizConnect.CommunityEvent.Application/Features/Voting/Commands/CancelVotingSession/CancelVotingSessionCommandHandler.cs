using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Voting.Commands.CancelVotingSession;
public sealed class CancelVotingSessionCommandHandler(TimeProvider clock, ICommunityAccessAuthorizer authorizer, IVotingFeatureGate feature, IOutboxStore outbox, IVotingStore repository) : IRequestHandler<CancelVotingSessionCommand, VotingDto>
{
    public async Task<VotingDto> Handle(CancelVotingSessionCommand message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var id = message.Id;
        // Ending a session stays possible after the package drops voting.
        await VotingAccess.RequireManagementAsync(authorizer, feature, tenant, CommunityPermissions.VOTING_MANAGE, ct, requireFeature: false);
        return await VotingAccess.WithLockAsync(repository, outbox, tenant, id, s =>
        {
            var wasOpen = s.Status == VotingSessionStatus.OPEN;
            VotingSessionRules.Cancel(s, message.Reason);
            if (wasOpen)
                outbox.Append(CommunityLifecycleMessages.VotingUpdate(s, $"Biểu quyết đã bị hủy. Lý do: {s.CancellationReason}", clock.GetUtcNow()));
            return Task.FromResult(VotingDto.From(s, clock.GetUtcNow()));
        }, ct);
    }
}
