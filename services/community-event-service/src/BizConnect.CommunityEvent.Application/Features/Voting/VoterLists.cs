using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Domain.Voting;
using Microsoft.Extensions.Logging;

namespace BizConnect.CommunityEvent.Application.Features.Voting;

/// <summary>Taking a session's voter list, shared by opening, the lifecycle sweep and an organizer's "take now".</summary>
internal static class VoterLists
{
    /// <summary>A reason the voter list must not be taken yet, recorded on the session for organizers.</summary>
    public sealed class BlockedException(string code) : Exception
    {
        public string Code { get; } = code;
    }

    /// <summary>The package may have lost voting since the session was opened ahead of its start. Taking the list would
    /// invite members who are then refused, so the sweep waits (and the session is cancelled at its closing time unless
    /// the package regains voting or an organizer cancels it first). An unanswered platform keeps its own code.</summary>
    public static async Task RequireCapabilityAsync(IVotingFeatureGate feature, Guid tenant, CancellationToken ct)
    {
        bool enabled;
        try
        {
            enabled = await feature.IsEnabledAsync(tenant, ct);
        }
        catch (Exception error) when (error is ExternalDependencyUnavailableException or TimeoutException or HttpRequestException)
        {
            throw new BlockedException("VOTING_CAPABILITY_UNAVAILABLE");
        }

        if (!enabled)
            throw new BlockedException(VotingCodes.Disabled);
    }

    /// <summary>The status and interruptions of the association; an unanswered platform keeps its own code for organizers.</summary>
    public static async Task<TenantStanding> StandingAsync(ICommunityPackagePolicy tenants, Guid tenant, CancellationToken ct)
    {
        try
        {
            return await tenants.StandingAsync(tenant, ct);
        }
        catch (ExternalDependencyUnavailableException)
        {
            throw new BlockedException("VOTING_CAPABILITY_UNAVAILABLE");
        }
    }

    /// <summary>Memberships valid now, from Company Membership. Called outside the session lock: the lookup can be slow.</summary>
    public static async Task<Guid[]> ResolveAsync(IVotingEligibilityProvider eligibility, Guid tenant, VotingEligibilityRequest request, CancellationToken ct)
    {
        var resolved = await eligibility.ResolveEligibleMembershipsAsync(tenant, request, ct);
        if (resolved is null || resolved.Any(id => id == Guid.Empty))
            throw new ExternalDependencyUnavailableException();
        return resolved.Distinct().ToArray();
    }

    /// <summary>Stores the list on the locked session; the caller's <see cref="VotingAccess.WithLockAsync{T}"/> then notifies the voters.</summary>
    /// <param name="now">Decides whether the list may still be taken.</param>
    /// <param name="historyReadAt">Just before the interruptions of the association were read; recorded as the time of the list.</param>
    public static int Take(IVotingStore repository, VotingSession session, Guid[] memberships, DateTimeOffset now, DateTimeOffset historyReadAt)
    {
        var snapshot = VotingSessionRules.Snapshot(session, memberships, now, historyReadAt);
        repository.AddSnapshot(snapshot, snapshot.Select(e => VoteParticipationRules.Create(e.VoteEligibilityId)).ToArray());
        return snapshot.Count;
    }

    /// <summary>A stable code for organizers; never the exception message, which may carry internal detail.</summary>
    public static string FailureCode(Exception error) => error switch
    {
        BlockedException blocked => blocked.Code,
        VotingEligibilityCapacityExceededException capacity => capacity.Code,
        ExternalDependencyUnavailableException or TimeoutException or HttpRequestException => "MEMBERSHIP_DIRECTORY_UNAVAILABLE",
        ForbiddenException => "VOTER_LIST_ACCESS_DENIED",
        _ => "VOTER_LIST_FAILED"
    };

    /// <summary>Records the failure on the session. A failure to record is logged, not thrown, so the original error is the one reported.</summary>
    public static async Task TryRecordFailureAsync(IVotingStore repository, Guid tenant, Guid id, Exception error, DateTimeOffset at, ILogger logger, CancellationToken ct)
    {
        try
        {
            await repository.WithLockedAsync(tenant, id, session =>
            {
                if (session is not null)
                    VotingSessionRules.RecordSnapshotFailure(session, FailureCode(error), at);
                return Task.FromResult(true);
            }, ct);
        }
        catch (Exception recordError) when (recordError is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            logger.LogWarning(recordError,
                "Could not record the voter list failure on the session. TenantId={TenantId} VotingSessionId={VotingSessionId} FailureCode={FailureCode}",
                tenant, id, FailureCode(error));
        }
    }
}
