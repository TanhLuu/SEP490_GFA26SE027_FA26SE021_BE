using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Domain.Voting;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Domain.ValueObjects;
namespace BizConnect.CommunityEvent.UnitTests.Common;
internal static class VotingData
{
    public static VotingWriteRequest Request() => new("Board decision", TestData.Now.AddHours(-1), TestData.Now.AddHours(1), VotingResultVisibility.PUBLISHED_AFTER_CLOSE, "SIMPLE_MAJORITY", Options: [new("Yes"), new("No")]);
    public static VotingSession Session(VotingSessionStatus status = VotingSessionStatus.DRAFT)
    {
        var s = VotingSessionRules.Create(TestData.Tenant, TestData.Account, Request().Configuration(), TestData.Now.AddDays(-1));
        if (status is VotingSessionStatus.OPEN or VotingSessionStatus.CLOSED) VotingSessionRules.Open(s, [TestData.Membership], TestData.Now);
        if (status == VotingSessionStatus.CLOSED) VotingSessionRules.Close(s, TestData.Now);
        if (status == VotingSessionStatus.CANCELLED) VotingSessionRules.Cancel(s);
        return s;
    }
    public static VotingSession Clone(VotingSession s)
    {
        var x = VotingSessionRules.Create(s.TenantId, s.CreatedByAccountId, new(s.Title, s.Description, s.OpensAt, s.ClosesAt, s.ResultVisibility, s.DecisionRule, s.ThresholdPercent, s.Options.Select(o => new VotingOptionInput(o.OptionText, o.SortOrder)).ToArray(), s.MinimumTurnoutPercent), s.CreatedAt);
        x.VotingSessionId = s.VotingSessionId; x.Status = s.Status; x.EligibilitySnapshottedAt = s.EligibilitySnapshottedAt; x.ClosedAt = s.ClosedAt; x.PublishedAt = s.PublishedAt;
        x.EligibilitySnapshotFailures = s.EligibilitySnapshotFailures; x.EligibilitySnapshotFailedAt = s.EligibilitySnapshotFailedAt; x.EligibilitySnapshotError = s.EligibilitySnapshotError;
        foreach (var (a,b) in x.Options.Zip(s.Options)) { a.VotingOptionId = b.VotingOptionId; a.VotingSessionId = s.VotingSessionId; }
        return x;
    }
}
internal sealed class VotingStore : IVotingStore, IVotingBallotStore, IVotingResultStore
{
    public List<VotingSession> Sessions { get; } = [];
    public List<VoteEligibility> Eligibility { get; } = [];
    public List<VoteParticipation> Participation { get; } = [];
    public List<Ballot> Ballots { get; } = [];
    public int Saves { get; private set; }
    public int ReadLocks { get; private set; }
    public Guid? LastMembership { get; private set; }
    public Action? BeforeLock { get; set; }
    /// <summary>Thrown once after the locked work, like a failed SaveChanges/commit: everything the work did is rolled back.</summary>
    public Exception? FailNextSave { get; set; }
    public VotingResultData? Result { get; set; }
    public void Seed(VotingSession session, bool snapshot = true)
    {
        Sessions.Add(session);
        if (snapshot) { var e = VoteEligibilityRules.Create(session.VotingSessionId, TestData.Membership, TestData.Now); AddSnapshot([e], [VoteParticipationRules.Create(e.VoteEligibilityId)]); }
    }
    public Task CreateAsync(VotingSession session, CancellationToken ct) { Sessions.Add(session); Saves++; return Task.CompletedTask; }
    private VotingSession? Find(Guid tenant, Guid id) => Sessions.SingleOrDefault(s => s.TenantId == tenant && s.VotingSessionId == id);
    public Task<VotingSession?> FindAsync(Guid tenantId, Guid sessionId, CancellationToken ct) { var s = Find(tenantId, sessionId); return Task.FromResult(s is null ? null : VotingData.Clone(s)); }
    public async Task<T> WithLockedAsync<T>(Guid tenantId, Guid sessionId, Func<VotingSession?, Task<T>> action, CancellationToken ct)
    {
        BeforeLock?.Invoke(); var s = Find(tenantId, sessionId); var working = s is null ? null : VotingData.Clone(s); var ec = Eligibility.Count; var pc = Participation.Count; var bc = Ballots.Count;
        var prior = Participation.Select(p => (p, p.HasVoted, p.VotedAt)).ToArray();
        try { var result = await action(working); if (FailNextSave is { } failure) { FailNextSave = null; throw failure; } if (s is not null) Sessions[Sessions.IndexOf(s)] = working!; Saves++; return result; }
        catch { Eligibility.RemoveRange(ec, Eligibility.Count - ec); Participation.RemoveRange(pc, Participation.Count - pc); Ballots.RemoveRange(bc, Ballots.Count - bc); foreach (var (p,v,t) in prior) { p.HasVoted = v; p.VotedAt = t; } throw; }
    }
    public Task<T> WithReadLockAsync<T>(Guid tenantId, Guid sessionId, Func<VotingSession?, Task<T>> query, CancellationToken ct) { ReadLocks++; var s = Find(tenantId, sessionId); return query(s is null ? null : VotingData.Clone(s)); }
    public void AddSnapshot(IReadOnlyList<VoteEligibility> snapshot, IReadOnlyList<VoteParticipation> participation) { Eligibility.AddRange(snapshot); Participation.AddRange(participation); }
    public Task<VoteParticipation?> ParticipationAsync(Guid sessionId, Guid membershipId, CancellationToken ct) => Task.FromResult((from e in Eligibility join p in Participation on e.VoteEligibilityId equals p.VoteEligibilityId where e.VotingSessionId == sessionId && e.MembershipId == membershipId select p).SingleOrDefault());
    public Task<PageResult<VotingSummary>> ListAsync(Guid tenantId, PageRequest page, Guid? membershipId, DateTimeOffset now, CancellationToken ct, string? view = null, string? status = null)
    {
        LastMembership = membershipId;
        var rows = Sessions.Where(s => s.TenantId == tenantId && (status is null || s.Status.ToString() == status) && (membershipId is null || Eligibility.Any(e => e.VotingSessionId == s.VotingSessionId && e.MembershipId == membershipId))).ToArray();
        return Task.FromResult(new PageResult<VotingSummary>(rows.Skip(page.Offset).Take(page.PageSize).Select(session => new VotingSummary(session.VotingSessionId, session.Title, session.Status, session.OpensAt, session.ClosesAt, ClosedAt: session.ClosedAt) { Phase = VotingSessionRules.Phase(session, now) }).ToArray(), rows.Length, page.Page, page.PageSize));
    }
    public Task<PageResult<VotingParticipant>> ParticipantsAsync(Guid tenant, Guid sessionId, PageRequest page, bool? hasVoted, CancellationToken ct)
    {
        var rows = (from e in Eligibility join p in Participation on e.VoteEligibilityId equals p.VoteEligibilityId where e.VotingSessionId == sessionId && (hasVoted is null || p.HasVoted == hasVoted) select new VotingParticipant(e.MembershipId, p.HasVoted)).ToArray();
        return Task.FromResult(new PageResult<VotingParticipant>(rows.Skip(page.Offset).Take(page.PageSize).ToArray(), rows.Length, page.Page, page.PageSize));
    }
    public Task<Guid?> EligibilityAsync(Guid session, Guid membership, CancellationToken ct) => Task.FromResult(Eligibility.SingleOrDefault(e => e.VotingSessionId == session && e.MembershipId == membership)?.VoteEligibilityId);
    public Task<bool> TryMarkVotedAsync(Guid eligibility, DateTimeOffset now, CancellationToken ct)
    {
        var p = Participation.SingleOrDefault(p => p.VoteEligibilityId == eligibility && !p.HasVoted); if (p is null) return Task.FromResult(false); p.HasVoted = true; p.VotedAt = now; return Task.FromResult(true);
    }
    public void AddBallot(Ballot ballot) => Ballots.Add(ballot);
    public Task<VotingResultData> ReadResultsAsync(Guid session, CancellationToken ct) => Task.FromResult(Result ?? new(Eligibility.LongCount(e => e.VotingSessionId == session), Ballots.Where(b => b.VotingSessionId == session).GroupBy(b => b.VotingOptionId).ToDictionary(g => g.Key, g => g.LongCount())));
}
internal sealed class VotingBoundary : IVotingFeatureGate, IVotingEligibilityProvider, IVotingMembershipResolver
{
    public bool Enabled { get; set; } = true;
    public Guid[] Members { get; set; } = [TestData.Membership];
    public VotingMembershipIdentity? Identity { get; set; } = new(TestData.Tenant, TestData.Account, TestData.Company, TestData.Membership);
    public Exception? Failure { get; set; }
    public Task<bool> IsEnabledAsync(Guid tenantId, CancellationToken ct) => Failure is null ? Task.FromResult(Enabled) : Task.FromException<bool>(Failure);
    public Task<IReadOnlyList<Guid>> ResolveEligibleMembershipsAsync(Guid tenantId, VotingEligibilityRequest request, CancellationToken ct) => Failure is null ? Task.FromResult<IReadOnlyList<Guid>>(Members) : Task.FromException<IReadOnlyList<Guid>>(Failure);
    public Task<VotingMembershipIdentity?> ResolveAsync(Guid tenantId, Guid accountId, Guid companyId, CancellationToken ct) => Failure is null ? Task.FromResult(Identity) : Task.FromException<VotingMembershipIdentity?>(Failure);
}
