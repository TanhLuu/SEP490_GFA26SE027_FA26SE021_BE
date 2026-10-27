using BizConnect.CommunityEvent.Domain;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Voting;
using BizConnect.CommunityEvent.Domain.Voting;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence;

public sealed class VotingRepository(CommunityEventDbContext db) : IVotingRepository
{
    public async Task CreateAsync(VotingSession session, CancellationToken ct)
    {
        db.VotingSessions.Add(session);
        await db.SaveChangesAsync(ct);
    }
    // Detached reads ensure the locked recheck cannot return an earlier tracked DRAFT.
    public Task<VotingSession?> FindAsync(Guid tenantId, Guid sessionId, CancellationToken ct) =>
        db.VotingSessions.AsNoTracking().Include(s => s.Options)
            .SingleOrDefaultAsync(s => s.TenantId == tenantId && s.VotingSessionId == sessionId, ct);

    public Task<T> WithLockedAsync<T>(Guid tenantId, Guid sessionId, Func<VotingSession, Task<T>> action, CancellationToken ct) =>
        WithRootLockAsync(tenantId, sessionId, action, true, ct);

    public Task<T> WithReadLockAsync<T>(Guid tenantId, Guid sessionId, Func<VotingSession, Task<T>> query, CancellationToken ct) =>
        WithRootLockAsync(tenantId, sessionId, query, false, ct);

    private async Task<T> WithRootLockAsync<T>(Guid tenantId, Guid sessionId, Func<VotingSession, Task<T>> action,
        bool saveChanges, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        VotingSession? session;
        if (db.Database.IsNpgsql())
            session = await db.VotingSessions.FromSqlInterpolated($"""
                SELECT * FROM voting_sessions WHERE tenant_id = {tenantId} AND voting_session_id = {sessionId} FOR UPDATE
                """).SingleOrDefaultAsync(ct);
        else if (db.Database.ProviderName == "Microsoft.EntityFrameworkCore.Sqlite")
            session = await db.VotingSessions.SingleOrDefaultAsync(s => s.TenantId == tenantId && s.VotingSessionId == sessionId, ct);
        else throw new NotSupportedException("A supported relational provider is required.");
        if (session is null) throw new NotFoundException();
        await db.Entry(session).Collection(s => s.Options).LoadAsync(ct);
        var previousStatus = session.Status;
        var previousPublication = session.PublishedAt;
        var result = await action(session);
        if (saveChanges && (previousStatus == VotingSessionStatus.DRAFT && session.Status == VotingSessionStatus.OPEN || previousPublication is null && session.PublishedAt is not null))
            db.OutboxMessages.Add(BizConnect.CommunityEvent.Application.Events.CommunityLifecycleMessages.Voting(session, session.PublishedAt is not null,
                session.PublishedAt ?? session.EligibilitySnapshottedAt!.Value));
        if (saveChanges) await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return result;
    }
    public void AddSnapshot(IReadOnlyList<VoteEligibility> snapshot)
    {
        db.VoteEligibilities.AddRange(snapshot);
        db.VoteParticipations.AddRange(snapshot.Select(e => VoteParticipation.Create(e.VoteEligibilityId)));
    }
    public Task<VoteParticipation?> ParticipationAsync(Guid sessionId, Guid membershipId, CancellationToken ct) =>
        db.VoteParticipations.AsNoTracking().SingleOrDefaultAsync(p => db.VoteEligibilities.Any(e =>
            e.VotingSessionId == sessionId && e.MembershipId == membershipId && e.VoteEligibilityId == p.VoteEligibilityId), ct);

    public async Task CastAsync(VotingSession session, Guid membershipId, Guid optionId, DateTimeOffset now, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is null) throw new InvalidOperationException("Casting requires the session transaction.");
        var eligibilityId = await db.VoteEligibilities.Where(e => e.VotingSessionId == session.VotingSessionId && e.MembershipId == membershipId)
            .Select(e => (Guid?)e.VoteEligibilityId).SingleOrDefaultAsync(ct) ?? throw new ForbiddenException();
        var ballot = Ballot.Create(session, optionId, now);
        var affected = await db.VoteParticipations.Where(p => p.VoteEligibilityId == eligibilityId && !p.HasVoted)
            .ExecuteUpdateAsync(setters => setters.SetProperty(p => p.HasVoted, true)
                .SetProperty(p => p.VotedAt, (DateTimeOffset?)now), ct);
        if (affected != 1) throw new ConflictException();
        db.Ballots.Add(ballot);
    }
    public async Task<PageResult<VotingSummary>> ListAsync(Guid tenantId, PageRequest page, Guid? membershipId, DateTimeOffset now, CancellationToken ct, string? view = null, string? status = null)
    {
        var query = db.VotingSessions.AsNoTracking().Where(s => s.TenantId == tenantId);
        if (status is not null) { var parsed=EnumText.Parse<VotingSessionStatus>(status); query = query.Where(s => s.Status == parsed); }
        if (membershipId is not null)
            query = query.Where(s => s.Status != VotingSessionStatus.DRAFT &&
                db.VoteEligibilities.Any(e => e.VotingSessionId == s.VotingSessionId && e.MembershipId == membershipId));
        if (membershipId is not null && view == "pending")
            query = query.Where(s => s.Status == VotingSessionStatus.OPEN && s.OpensAt <= now && s.ClosesAt > now &&
                !db.VoteEligibilities.Any(e => e.VotingSessionId == s.VotingSessionId && e.MembershipId == membershipId && db.VoteParticipations.Any(p => p.VoteEligibilityId == e.VoteEligibilityId && p.HasVoted)));
        if (membershipId is not null && view == "voted")
            query = query.Where(s => db.VoteEligibilities.Any(e => e.VotingSessionId == s.VotingSessionId && e.MembershipId == membershipId && db.VoteParticipations.Any(p => p.VoteEligibilityId == e.VoteEligibilityId && p.HasVoted)));
        if (membershipId is not null && view == "closed")
            query = query.Where(s => s.Status == VotingSessionStatus.CLOSED || s.Status == VotingSessionStatus.CANCELLED || s.Status == VotingSessionStatus.OPEN && s.ClosesAt <= now);
        var total = await query.LongCountAsync(ct);
        var ordered = view == "pending"
            ? query.OrderBy(s => s.ClosesAt).ThenByDescending(s => s.CreatedAt).ThenBy(s => s.VotingSessionId)
            : query.OrderByDescending(s => s.CreatedAt).ThenBy(s => s.VotingSessionId);
        var items = await ordered.Skip(page.Offset).Take(page.PageSize)
            .Select(s => new VotingSummary(s.VotingSessionId, s.Title, s.Status, s.OpensAt, s.ClosesAt,
                membershipId != null && db.VoteEligibilities.Any(e => e.VotingSessionId == s.VotingSessionId && e.MembershipId == membershipId && db.VoteParticipations.Any(p => p.VoteEligibilityId == e.VoteEligibilityId && p.HasVoted)))).ToListAsync(ct);
        return new(items, total, page.Page, page.PageSize);
    }
    public async Task<PageResult<VotingParticipant>> ParticipantsAsync(Guid tenant, Guid sessionId, PageRequest page, bool? hasVoted, CancellationToken ct)
    {
        var query = from e in db.VoteEligibilities.AsNoTracking()
                    join s in db.VotingSessions on e.VotingSessionId equals s.VotingSessionId
                    join p in db.VoteParticipations on e.VoteEligibilityId equals p.VoteEligibilityId
                    where s.TenantId == tenant && s.VotingSessionId == sessionId && (hasVoted == null || p.HasVoted == hasVoted)
                    orderby e.MembershipId
                    select new VotingParticipant(e.MembershipId, p.HasVoted);
        var total = await query.LongCountAsync(ct);
        return new(await query.Skip(page.Offset).Take(page.PageSize).ToArrayAsync(ct), total, page.Page, page.PageSize);
    }
    public async Task<VotingResults> ResultsAsync(VotingSession session, CancellationToken ct)
    {
        var eligible = await db.VoteEligibilities.LongCountAsync(e => e.VotingSessionId == session.VotingSessionId, ct);
        var counts = await db.Ballots.Where(b => b.VotingSessionId == session.VotingSessionId).GroupBy(b => b.VotingOptionId)
            .Select(g => new { OptionId = g.Key, Count = g.LongCount() }).ToDictionaryAsync(x => x.OptionId, x => x.Count, ct);
        return VotingResultCalculator.Calculate(session, eligible, counts);
    }
}
