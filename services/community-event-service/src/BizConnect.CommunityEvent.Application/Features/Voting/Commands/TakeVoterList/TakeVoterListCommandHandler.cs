using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Domain.Rules;
using MediatR;
using Microsoft.Extensions.Logging;

namespace BizConnect.CommunityEvent.Application.Features.Voting.Commands.TakeVoterList;
public sealed class TakeVoterListCommandHandler(IVotingStore repository, IVotingEligibilityProvider eligibility, TimeProvider clock, ICommunityAccessAuthorizer authorizer,
    IVotingFeatureGate feature, IOutboxStore outbox, ICommunityPackagePolicy tenants, ILogger<TakeVoterListCommandHandler> logger) : IRequestHandler<TakeVoterListCommand, VotingDto>
{
    private const string NotDueMessage = "Chỉ chốt được danh sách cử tri của phiên đang mở, đã đến giờ bắt đầu và chưa đến giờ đóng.";

    public async Task<VotingDto> Handle(TakeVoterListCommand message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var id = message.Id;
        await VotingAccess.RequireManagementAsync(authorizer, feature, tenant, CommunityPermissions.VOTING_MANAGE, ct);
        var session = await repository.FindAsync(tenant, id, ct) ?? throw new NotFoundException();
        // A repeated click, or the sweep finishing first, returns the session as it is.
        if (session.EligibilitySnapshottedAt is not null)
            return VotingDto.From(session, clock.GetUtcNow());
        if (!VotingSessionRules.SnapshotDue(session, clock.GetUtcNow()))
            throw new VotingStateException(NotDueMessage, VotingCodes.VoterListNotDue);

        Guid[] memberships;
        try
        {
            memberships = await VoterLists.ResolveAsync(eligibility, tenant, new VotingEligibilityRequest(), ct);
        }
        catch (Exception error) when (error is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            await VoterLists.TryRecordFailureAsync(repository, tenant, id, error, clock.GetUtcNow(), logger, ct);
            throw;
        }

        // Read after the lookup, which can be slow: the association may have been suspended and restored meanwhile.
        var historyReadAt = clock.GetUtcNow();
        var standing = await tenants.StandingAsync(tenant, ct);
        // Same lock as the sweep: whichever comes second sees the list already taken.
        return await VotingAccess.WithLockAsync(repository, outbox, tenant, id, s =>
        {
            var lockedAt = clock.GetUtcNow();
            if (s.EligibilitySnapshottedAt is null)
            {
                if (!VotingSessionRules.SnapshotDue(s, lockedAt))
                    throw new VotingStateException(NotDueMessage, VotingCodes.VoterListNotDue);
                VotingAccess.RequireUninterrupted(standing, s, lockedAt);
                VoterLists.Take(repository, s, memberships, lockedAt, historyReadAt);
            }

            return Task.FromResult(VotingDto.From(s, lockedAt));
        }, ct);
    }
}
