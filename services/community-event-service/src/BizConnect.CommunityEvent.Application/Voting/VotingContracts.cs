using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Voting;

namespace BizConnect.CommunityEvent.Application.Voting;

public sealed record VotingWriteRequest(string Title, DateTimeOffset OpensAt, DateTimeOffset ClosesAt,
    string ResultVisibility = "INTERNAL_ONLY", string DecisionRule = "NONE", decimal? ThresholdPercent = null,
    string? Description = null, IReadOnlyList<VotingOptionInput>? Options = null)
{
    public VotingConfiguration Configuration() => new(Title, Description, OpensAt, ClosesAt, ResultVisibility,
        DecisionRule, ThresholdPercent, Options);
}
public sealed record VotingEligibilityRequest(IReadOnlyList<Guid>? MembershipTierIds = null,
    IReadOnlyList<Guid>? OrganizationUnitIds = null)
{
    public VotingEligibilityRequest ValidatedCopy()
    {
        static Guid[] Copy(IReadOnlyList<Guid>? ids)
        {
            if (ids?.Count > 100 || ids?.Contains(Guid.Empty) == true) throw new ArgumentException("Invalid eligibility criteria.");
            return (ids ?? []).Distinct().ToArray();
        }
        return new(Copy(MembershipTierIds), Copy(OrganizationUnitIds));
    }
}
public sealed record CastVoteRequest(Guid VotingOptionId);
public sealed record VoteReceipt(bool Accepted, DateTimeOffset VotedAt);
public sealed record VotingOptionDto(Guid VotingOptionId, string OptionText, int SortOrder);
public sealed record VotingSummary(Guid VotingSessionId, string Title, string Status, DateTimeOffset OpensAt, DateTimeOffset ClosesAt);
public sealed record VotingParticipationDto(Guid VotingSessionId, string Title, string Status, bool Eligible, bool HasVoted,
    DateTimeOffset OpensAt, DateTimeOffset ClosesAt, IReadOnlyList<VotingOptionDto> Options);
public sealed record VotingDto(Guid VotingSessionId, Guid TenantId, string Title, string? Description, string Status,
    DateTimeOffset OpensAt, DateTimeOffset ClosesAt, string ResultVisibility, string DecisionRule, decimal? ThresholdPercent,
    DateTimeOffset? EligibilitySnapshottedAt, DateTimeOffset? ClosedAt, DateTimeOffset? PublishedAt,
    Guid CreatedByAccountId, DateTimeOffset CreatedAt, IReadOnlyList<VotingOptionDto> Options)
{
    public static VotingOptionDto[] OptionsFor(VotingSession s) => s.Options.OrderBy(o => o.SortOrder).ThenBy(o => o.VotingOptionId)
        .Select(o => new VotingOptionDto(o.VotingOptionId, o.OptionText, o.SortOrder)).ToArray();
    public static VotingDto From(VotingSession s) => new(s.VotingSessionId, s.TenantId, s.Title, s.Description, s.Status,
        s.OpensAt, s.ClosesAt, s.ResultVisibility, s.DecisionRule, s.ThresholdPercent, s.EligibilitySnapshottedAt,
        s.ClosedAt, s.PublishedAt, s.CreatedByAccountId, s.CreatedAt, OptionsFor(s));
}
public sealed record VotingOptionResult(Guid VotingOptionId, string OptionText, long Count, decimal Percentage);
public sealed record VotingDecision(string Rule, IReadOnlyList<Guid> QualifyingOptionIds, bool IsTie);
public sealed record VotingResults(Guid VotingSessionId, long TotalEligible, long TotalVotesCast, decimal TurnoutPercentage,
    IReadOnlyList<VotingOptionResult> Options, VotingDecision? Decision);

public static class VotingResultCalculator
{
    public static VotingResults Calculate(VotingSession session, long eligible, IReadOnlyDictionary<Guid, long> counts)
    {
        var total = counts.Values.Sum();
        var options = VotingDto.OptionsFor(session).Select(o => new VotingOptionResult(o.VotingOptionId, o.OptionText,
            counts.GetValueOrDefault(o.VotingOptionId), total == 0 ? 0 : 100m * counts.GetValueOrDefault(o.VotingOptionId) / total)).ToArray();
        VotingDecision? decision = null;
        if (session.DecisionRule != "NONE")
        {
            var max = options.Length == 0 ? 0 : options.Max(o => o.Count);
            var qualifying = options.Where(o => total > 0 && (session.DecisionRule switch
            {
                "HIGHEST_VOTES" => o.Count == max,
                "SIMPLE_MAJORITY" => o.Count * 100m > total * 50m,
                "SUPERMAJORITY_PERCENT" => o.Count * 100m >= total * session.ThresholdPercent!.Value,
                _ => false
            })).Select(o => o.VotingOptionId).ToArray();
            decision = new(session.DecisionRule, qualifying, session.DecisionRule == "HIGHEST_VOTES" && qualifying.Length > 1);
        }
        return new(session.VotingSessionId, eligible, total, eligible == 0 ? 0 : 100m * total / eligible, options, decision);
    }
}

public interface IVotingRepository
{
    Task CreateAsync(VotingSession session, CancellationToken ct);
    Task<VotingSession?> FindAsync(Guid tenantId, Guid sessionId, CancellationToken ct);
    Task<T> WithLockedAsync<T>(Guid tenantId, Guid sessionId, Func<VotingSession, Task<T>> action, CancellationToken ct);
    // Consistent results snapshot under the same root lock, without SaveChanges.
    Task<T> WithReadLockAsync<T>(Guid tenantId, Guid sessionId, Func<VotingSession, Task<T>> query, CancellationToken ct);
    void AddSnapshot(IReadOnlyList<VoteEligibility> snapshot);
    Task<VoteParticipation?> ParticipationAsync(Guid sessionId, Guid membershipId, CancellationToken ct);
    Task CastAsync(VotingSession session, Guid membershipId, Guid optionId, DateTimeOffset now, CancellationToken ct);
    Task<PageResult<VotingSummary>> ListAsync(Guid tenantId, PageRequest page, Guid? membershipId, DateTimeOffset now, CancellationToken ct);
    Task<VotingResults> ResultsAsync(VotingSession session, CancellationToken ct);
}
