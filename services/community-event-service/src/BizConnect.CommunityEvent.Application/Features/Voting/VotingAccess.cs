using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Domain.Voting;

namespace BizConnect.CommunityEvent.Application.Features.Voting;

/// <summary>Shared voting access checks: a tenant permission, plus the voting package feature unless the action is exempt from it.</summary>
internal static class VotingAccess
{
    /// <param name="requireFeature">False for reads of history and for ending a session (cancel, close early):
    /// a package change must not leave an open session that nobody can finish. Creating, editing and opening stay gated.</param>
    public static async Task RequireManagementAsync(ICommunityAccessAuthorizer authorizer, IVotingFeatureGate feature, Guid tenantId, string permission,
        CancellationToken ct, bool requireFeature = true)
    {
        // No unit ownership exists in the canonical schema: never pass a caller-provided unit.
        authorizer.EnsureTenantPermission(tenantId, permission);
        if (requireFeature)
            await RequireEnabledAsync(feature, tenantId, ct);
    }

    public static async Task RequireEnabledAsync(IVotingFeatureGate feature, Guid tenantId, CancellationToken ct)
    {
        if (!await feature.IsEnabledAsync(tenantId, ct))
            throw new ForbiddenException(VotingCodes.Disabled);
    }

    /// <summary>The association stopped operating during the voting time: the lifecycle sweep cancels the session without a result.</summary>
    public static bool Interrupted(TenantStanding standing, VotingSession session, DateTimeOffset now) =>
        standing.Interruptions.Any(x => VotingSessionRules.Interrupted(session, x.From, x.To, now));

    public static void RequireUninterrupted(TenantStanding standing, VotingSession session, DateTimeOffset now)
    {
        if (Interrupted(standing, session, now))
            throw new VotingStateException("The association was suspended during the voting time.", VotingCodes.Interrupted);
    }

    /// <summary>Runs a change on the locked session and records the opening (when the voter list is taken) or result publication it causes.</summary>
    public static Task<T> WithLockAsync<T>(IVotingStore repository, IOutboxStore outbox, Guid tenant, Guid id, Func<VotingSession, Task<T>> work,
        CancellationToken ct) => repository.WithLockedAsync(tenant, id, async entity =>
    {
        var session = entity ?? throw new NotFoundException();
        var previousSnapshot = session.EligibilitySnapshottedAt;
        var previousPublication = session.PublishedAt;
        var result = await work(session);
        if (previousSnapshot is null && session.EligibilitySnapshottedAt is not null || previousPublication is null && session.PublishedAt is not null)
            outbox.Append(CommunityLifecycleMessages.Voting(session, session.PublishedAt is not null, session.PublishedAt ?? session.EligibilitySnapshottedAt!.Value));
        return result;
    }, ct);
}
