using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Domain.ValueObjects;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Voting;

namespace BizConnect.CommunityEvent.Application.Features.Voting;
public interface IVotingFeatureGate
{
    Task<bool> IsEnabledAsync(Guid tenantId, CancellationToken ct);
}

public interface IVotingEligibilityProvider
{
    Task<IReadOnlyList<Guid>> ResolveEligibleMembershipsAsync(Guid tenantId, VotingEligibilityRequest request, CancellationToken ct);
}

// A current representation mapping, not a fresh assessment of snapshot eligibility.
public sealed record VotingMembershipIdentity(Guid TenantId, Guid AccountId, Guid CompanyId, Guid MembershipId);
public interface IVotingMembershipResolver
{
    Task<VotingMembershipIdentity?> ResolveAsync(Guid tenantId, Guid accountId, Guid companyId, CancellationToken ct);
}

public sealed class UnavailableVotingBoundary : IVotingFeatureGate, IVotingEligibilityProvider, IVotingMembershipResolver
{
    public Task<bool> IsEnabledAsync(Guid tenantId, CancellationToken ct) => throw new ExternalDependencyUnavailableException();
    public Task<IReadOnlyList<Guid>> ResolveEligibleMembershipsAsync(Guid tenantId, VotingEligibilityRequest request, CancellationToken ct) => throw new ExternalDependencyUnavailableException();
    public Task<VotingMembershipIdentity?> ResolveAsync(Guid tenantId, Guid accountId, Guid companyId, CancellationToken ct) => throw new ExternalDependencyUnavailableException();
}

public sealed record VotingWriteRequest(string Title, DateTimeOffset OpensAt, DateTimeOffset ClosesAt, VotingResultVisibility ResultVisibility = VotingResultVisibility.INTERNAL_ONLY, string DecisionRule = "NONE", decimal? ThresholdPercent = null, string? Description = null, IReadOnlyList<VotingOptionInput>? Options = null, decimal? MinimumTurnoutPercent = 50m)
{
    public VotingConfiguration Configuration() => new(Title, Description, OpensAt, ClosesAt, ResultVisibility, DecisionRule, ThresholdPercent, Options, MinimumTurnoutPercent ?? throw new ArgumentException("Minimum turnout is required."));
}

[System.Text.Json.Serialization.JsonUnmappedMemberHandling(System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow)]
public sealed record VotingEligibilityRequest;
public sealed record CastVoteRequest(Guid VotingOptionId);
public sealed record VoteReceipt(bool Accepted, DateTimeOffset VotedAt);
public sealed record VotingOptionDto(Guid VotingOptionId, string OptionText, int SortOrder);
public sealed record VotingSummary(Guid VotingSessionId, string Title, VotingSessionStatus Status, DateTimeOffset OpensAt, DateTimeOffset ClosesAt, bool HasVoted = false, DateTimeOffset? ClosedAt = null)
{
    /// <summary>What the session means at read time (see VotingSessionRules.Phase); Status stays the stored lifecycle.</summary>
    public VotingPhase? Phase { get; init; }
}

public sealed record VotingParticipationDto(Guid VotingSessionId, string Title, VotingSessionStatus Status, bool Eligible, bool HasVoted, DateTimeOffset OpensAt, DateTimeOffset ClosesAt, IReadOnlyList<VotingOptionDto> Options, string? Description = null, string? DecisionRule = null, decimal? ThresholdPercent = null, decimal? MinimumTurnoutPercent = null, string? CancellationReason = null, string? CloseReason = null, VotingResultVisibility? ResultVisibility = null, DateTimeOffset? PublishedAt = null, DateTimeOffset? ClosedAt = null)
{
    public VotingPhase? Phase { get; init; }
}

public sealed record VotingDto(Guid VotingSessionId, Guid TenantId, string Title, string? Description, VotingSessionStatus Status, DateTimeOffset OpensAt, DateTimeOffset ClosesAt, VotingResultVisibility ResultVisibility, string DecisionRule, decimal? ThresholdPercent, DateTimeOffset? EligibilitySnapshottedAt, DateTimeOffset? ClosedAt, DateTimeOffset? PublishedAt, Guid CreatedByAccountId, DateTimeOffset CreatedAt, IReadOnlyList<VotingOptionDto> Options, decimal? MinimumTurnoutPercent = null, string? CancellationReason = null, string? CloseReason = null)
{
    public static VotingOptionDto[] OptionsFor(VotingSession s) => s.Options.OrderBy(o => o.SortOrder).ThenBy(o => o.VotingOptionId).Select(o => new VotingOptionDto(o.VotingOptionId, o.OptionText, o.SortOrder)).ToArray();
    /// <summary>Set only on responses (<see cref="From(VotingSession, DateTimeOffset)"/>): it depends on the clock, so a serialized
    /// DTO without it can be compared across reads to detect a concurrent edit.</summary>
    public VotingPhase? Phase { get; init; }

    /// <summary>Failed attempts to take the voter list, the last failure time and its stable code; organizers see them while the list is not taken.</summary>
    public int EligibilitySnapshotFailures { get; init; }
    public DateTimeOffset? EligibilitySnapshotFailedAt { get; init; }
    public string? EligibilitySnapshotError { get; init; }

    public static VotingDto From(VotingSession s) => new(s.VotingSessionId, s.TenantId, s.Title, s.Description, s.Status, s.OpensAt, s.ClosesAt, s.ResultVisibility, s.DecisionRule, s.ThresholdPercent, s.EligibilitySnapshottedAt, s.ClosedAt, s.PublishedAt, s.CreatedByAccountId, s.CreatedAt, OptionsFor(s), s.MinimumTurnoutPercent, s.CancellationReason, s.CloseReason)
    {
        EligibilitySnapshotFailures = s.EligibilitySnapshotFailures,
        EligibilitySnapshotFailedAt = s.EligibilitySnapshotFailedAt,
        EligibilitySnapshotError = s.EligibilitySnapshotError
    };

    public static VotingDto From(VotingSession s, DateTimeOffset now) => From(s) with { Phase = VotingSessionRules.Phase(s, now) };
}

public sealed record VotingOptionResult(Guid VotingOptionId, string OptionText, long Count, decimal Percentage);
public sealed record VotingDecision(string Rule, IReadOnlyList<Guid> QualifyingOptionIds, bool IsTie);
public sealed record VotingResults(Guid VotingSessionId, long TotalEligible, long TotalVotesCast, decimal TurnoutPercentage, IReadOnlyList<VotingOptionResult> Options, VotingDecision? Decision, decimal? MinimumTurnoutPercent = null, long RequiredVotes = 0, bool QuorumReached = true, bool Recognized = false);
public sealed record VotingParticipant(Guid MembershipId, bool HasVoted);
public sealed class VotingEligibilityCapacityExceededException : ExternalDependencyUnavailableException
{
    public const string ErrorCode = "COMMUNITY_LOOKUP_TOO_LARGE";
    public string Code => ErrorCode;
}
public interface IVotingStore
{
    Task CreateAsync(VotingSession session, CancellationToken ct);
    Task<VotingSession?> FindAsync(Guid tenantId, Guid sessionId, CancellationToken ct);
    Task<T> WithLockedAsync<T>(Guid tenantId, Guid sessionId, Func<VotingSession?, Task<T>> action, CancellationToken ct);
    // Consistent results snapshot under the same root lock, without SaveChanges.
    Task<T> WithReadLockAsync<T>(Guid tenantId, Guid sessionId, Func<VotingSession?, Task<T>> query, CancellationToken ct);
    void AddSnapshot(IReadOnlyList<VoteEligibility> snapshot, IReadOnlyList<VoteParticipation> participation);
    Task<VoteParticipation?> ParticipationAsync(Guid sessionId, Guid membershipId, CancellationToken ct);
    Task<PageResult<VotingSummary>> ListAsync(Guid tenantId, PageRequest page, Guid? membershipId, DateTimeOffset now, CancellationToken ct, string? view = null, string? status = null);
    Task<PageResult<VotingParticipant>> ParticipantsAsync(Guid tenant, Guid sessionId, PageRequest page, bool? hasVoted, CancellationToken ct);
}

public sealed record VotingResultData(long Eligible, IReadOnlyDictionary<Guid, long> Counts);
public interface IVotingBallotStore
{
    Task<Guid?> EligibilityAsync(Guid session, Guid membership, CancellationToken ct);
    Task<bool> TryMarkVotedAsync(Guid eligibility, DateTimeOffset now, CancellationToken ct);
    void AddBallot(Ballot ballot);
}

public interface IVotingResultStore
{
    Task<VotingResultData> ReadResultsAsync(Guid session, CancellationToken ct);
}

public sealed record VotingParticipantView(Guid MembershipId, bool HasVoted, string CompanyName);

/// <summary>Problem codes of voting refusals, so clients can tell the reason apart from a generic 403/409.</summary>
public static class VotingCodes
{
    /// <summary>The association's platform package does not include voting.</summary>
    public const string Disabled = "VOTING_DISABLED";
    /// <summary>Only the business owner of a member company votes; association staff never do.</summary>
    public const string RoleNotAllowed = "VOTING_ROLE_NOT_ALLOWED";
    /// <summary>The company has no membership in this association that can vote.</summary>
    public const string MembershipRequired = "VOTING_MEMBERSHIP_REQUIRED";
    /// <summary>The company is not in this session's voter list (it was taken at the start time).</summary>
    public const string NotEligible = "VOTING_NOT_ELIGIBLE";
    /// <summary>The voter list can only be taken for an open session that has started and has not reached its closing time.</summary>
    public const string VoterListNotDue = "VOTING_VOTER_LIST_NOT_DUE";
    /// <summary>The association was suspended during the voting time, so the session is about to be cancelled without a result.</summary>
    public const string Interrupted = "VOTING_INTERRUPTED";
}
