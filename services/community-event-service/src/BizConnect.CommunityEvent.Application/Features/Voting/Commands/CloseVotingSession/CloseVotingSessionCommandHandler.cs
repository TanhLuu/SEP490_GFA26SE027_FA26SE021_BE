using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Voting.Commands.CloseVotingSession;
public sealed class CloseVotingSessionCommandHandler(TimeProvider clock, ICommunityAccessAuthorizer authorizer, IVotingFeatureGate feature, IOutboxStore outbox, IVotingStore repository) : IRequestHandler<CloseVotingSessionCommand, VotingDto>
{
    public async Task<VotingDto> Handle(CloseVotingSessionCommand message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var id = message.Id;
        // Ending a session stays possible after the package drops voting.
        await VotingAccess.RequireManagementAsync(authorizer, feature, tenant, CommunityPermissions.VOTING_MANAGE, ct, requireFeature: false);
        return await VotingAccess.WithLockAsync(repository, outbox, tenant, id, s =>
        {
            VotingSessionRules.CloseEarly(s, message.Reason, clock.GetUtcNow());
            if (s.CloseReason is not null)
                outbox.Append(CommunityLifecycleMessages.VotingUpdate(s, $"Biểu quyết đã kết thúc sớm. Lý do: {s.CloseReason}", clock.GetUtcNow()));
            return Task.FromResult(VotingDto.From(s, clock.GetUtcNow()));
        }, ct);
    }
}
