using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using BizConnect.B2BNetworking.Application.Features.Recommendations;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Stores;

/// <summary>
/// Persisted recommendation lists. Every mutation is a short optimistic-concurrency unit (the list's Version is
/// its concurrency token); a lost race returns false or is skipped and the next sweep reconciles.
/// </summary>
public sealed class RecommendationStore(B2BNetworkingDbContext db, IClock clock) : IRecommendationStore
{
    private const int KeyBatch = 200;

    public async Task<StoredRecommendationSet?> NeedSetAsync(Guid need, Guid tenant, CancellationToken ct) =>
        Map(await db.NeedRecommendationSets.AsNoTracking().Include(x => x.Items)
            .SingleOrDefaultAsync(x => x.BusinessNeedId == need && x.TenantId == tenant, ct),
            x => x.Items.Select(i => new RecommendedCompany(i.CompanyId, i.LexicalScore, i.CandidateSourceVersion, i.ScoreKind, i.MatchedPostId, i.MatchedPostVersion)));

    private static StoredRecommendationSet? Map<T>(T? set, Func<T, IEnumerable<RecommendedCompany>> items) where T : RecommendationSetState =>
        set is null ? null : new(set.DirtySince, set.LastErrorCode, set.GeneratedAt, items(set).ToArray(), set.SubjectVersion, set.CandidateSetVersion);

    public async Task<bool> SaveAsync(RecommendationKey key, long subjectVersion, string candidateSetVersion, Guid? runId,
        IReadOnlyList<RecommendedCompany> items, DateTimeOffset now, CancellationToken ct)
    {
        db.ChangeTracker.Clear();
        try
        {
            var set = await db.NeedRecommendationSets.Include(x => x.Items)
                .SingleOrDefaultAsync(x => x.BusinessNeedId == key.SubjectId && x.TenantId == key.TenantId, ct);
            if (set is null) db.NeedRecommendationSets.Add(set = NeedRecommendationSetRules.Create(key.SubjectId, key.TenantId, now));
            set.Complete(subjectVersion, candidateSetVersion, runId, items, now);
            await db.SaveChangesAsync(ct);
            return true;
        }
        // Concurrent refresh/sweep/scope removal: keep whatever is stored now; change detection re-marks if needed.
        catch (DbUpdateException error) when (PostgresFailure.IsRecommendationRace(error)) { return false; }
        finally { db.ChangeTracker.Clear(); }
    }

    public async Task DeleteAsync(RecommendationKey key, CancellationToken ct)
    {
        db.ChangeTracker.Clear();
        await db.NeedRecommendationSets.Where(x => x.BusinessNeedId == key.SubjectId && x.TenantId == key.TenantId).ExecuteDeleteAsync(ct);
    }

    public async Task<IReadOnlyList<RecommendationKey>> DueAsync(DateTimeOffset now, int limit, CancellationToken ct)
    {
        var needs = await db.NeedRecommendationSets.AsNoTracking()
            .Where(x => x.DirtySince != null && (x.NextAttemptAt == null || x.NextAttemptAt <= now) && (x.LockedUntil == null || x.LockedUntil <= now))
            .OrderBy(x => x.DirtySince).Take(limit)
            .Select(x => new { x.BusinessNeedId, x.TenantId, x.DirtySince }).ToListAsync(ct);
        return needs.Select(x => new RecommendationKey(RecommendationKey.Need, x.BusinessNeedId, x.TenantId)).ToArray();
    }

    public Task<bool> ClaimAsync(RecommendationKey key, DateTimeOffset now, TimeSpan lease, CancellationToken ct) =>
        MutateAsync(key, set => { if (!set.IsDue(now)) return false; set.Claim(now, lease); return true; }, ct);

    public Task FailAsync(RecommendationKey key, string code, DateTimeOffset now, CancellationToken ct) =>
        MutateAsync(key, set => { set.Fail(code, now, RecommendationSetStateRules.Backoff(set.Attempts)); return true; }, ct);

    public async Task<int> MarkDirtyAsync(IReadOnlyCollection<RecommendationKey> keys, DateTimeOffset now, CancellationToken ct)
    {
        var marked = 0;
        foreach (var key in keys)
            if (await MutateAsync(key, set => { var clean = set.DirtySince is null; set.MarkDirty(now); return clean; }, ct)) marked++;
        return marked;
    }

    public async Task<int> MarkNeedDirtyAsync(Guid need, DateTimeOffset now, CancellationToken ct)
    {
        var tenants = await db.NeedRecommendationSets.AsNoTracking().Where(x => x.BusinessNeedId == need).Select(x => x.TenantId).ToListAsync(ct);
        return await MarkDirtyAsync(tenants.Select(t => new RecommendationKey(RecommendationKey.Need, need, t)).ToArray(), now, ct);
    }

    private async Task<bool> MutateAsync(RecommendationKey key, Func<RecommendationSetState, bool> change, CancellationToken ct)
    {
        db.ChangeTracker.Clear();
        try
        {
            RecommendationSetState? set = await db.NeedRecommendationSets.SingleOrDefaultAsync(x => x.BusinessNeedId == key.SubjectId && x.TenantId == key.TenantId, ct);
            if (set is null || !change(set)) return false;
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateConcurrencyException) { return false; }
        finally { db.ChangeTracker.Clear(); }
    }

    public async Task<IReadOnlyList<RecommendationSubjectCandidate>> MissingSetsAsync(CancellationToken ct)
    {
        var needs = await (from need in db.BusinessNeeds.AsNoTracking()
                           join scope in db.BusinessNeedScopes.AsNoTracking() on need.BusinessNeedId equals scope.BusinessNeedId
                           where need.Status == BusinessNeedStatus.ACTIVE &&
                                 !db.NeedRecommendationSets.Any(s => s.BusinessNeedId == scope.BusinessNeedId && s.TenantId == scope.TenantId)
                           select new { need.BusinessNeedId, scope.TenantId, need.CompanyId, need.Status, need.Version, need.NeedType, need.ExpiresAt, need.RequiredUntil })
            .ToListAsync(ct);
        return needs.Select(x => new RecommendationSubjectCandidate(new(RecommendationKey.Need, x.BusinessNeedId, x.TenantId),
                new(x.CompanyId, x.Status.ToString(), x.Version, x.NeedType.ToString(), x.ExpiresAt, x.RequiredUntil)))
            .ToArray();
    }

    public async Task<int> CreateAsync(IReadOnlyCollection<RecommendationKey> keys, DateTimeOffset now, CancellationToken ct)
    {
        var created = 0;
        foreach (var batch in keys.Chunk(KeyBatch))
        {
            db.ChangeTracker.Clear();
            foreach (var key in batch)
                db.NeedRecommendationSets.Add(NeedRecommendationSetRules.Create(key.SubjectId, key.TenantId, now));
            try { created += await db.SaveChangesAsync(ct); }
            catch (DbUpdateException error) when (PostgresFailure.IsRecommendationRace(error))
            {
                // A concurrent writer created some of them (or a subject vanished); retry one by one.
                db.ChangeTracker.Clear();
                foreach (var key in batch)
                {
                    db.NeedRecommendationSets.Add(NeedRecommendationSetRules.Create(key.SubjectId, key.TenantId, now));
                    try { created += await db.SaveChangesAsync(ct); } catch (DbUpdateException race) when (PostgresFailure.IsRecommendationRace(race)) { }
                    db.ChangeTracker.Clear();
                }
            }
            db.ChangeTracker.Clear();
        }
        return created;
    }

    public async Task<IReadOnlyList<RecommendationSetVersions>> VersionsAsync(CancellationToken ct)
    {
        var needs = await (from set in db.NeedRecommendationSets.AsNoTracking()
                           join need in db.BusinessNeeds.AsNoTracking() on set.BusinessNeedId equals need.BusinessNeedId
                           select new
                           {
                               set.BusinessNeedId,
                               set.TenantId,
                               set.DirtySince,
                               set.SubjectVersion,
                               set.CandidateSetVersion,
                               set.GeneratedAt,
                               need.CompanyId,
                               need.Status,
                               need.Version,
                               need.NeedType,
                               need.ExpiresAt,
                               need.RequiredUntil
                           }).ToListAsync(ct);
        return needs.Select(x => new RecommendationSetVersions(new(RecommendationKey.Need, x.BusinessNeedId, x.TenantId), x.DirtySince is not null,
                x.SubjectVersion, x.CandidateSetVersion, x.GeneratedAt,
                new(x.CompanyId, x.Status.ToString(), x.Version, x.NeedType.ToString(), x.ExpiresAt, x.RequiredUntil)))
            .ToArray();
    }

    public async Task<IReadOnlySet<Guid>> ActiveMembersAsync(Guid tenant, CancellationToken ct) =>
        (await db.Memberships.AsNoTracking().Where(m => m.TenantId == tenant && m.Status == "ACTIVE" &&
                db.Companies.Any(c => c.CompanyId == m.CompanyId && c.Status == "ACTIVE"))
            .Select(m => m.CompanyId).Distinct().ToListAsync(ct)).ToHashSet();

    public async Task<IReadOnlyDictionary<Guid, RecommendationFeedbackState>> FeedbackAsync(Guid need, CancellationToken ct) =>
        (await db.NeedRecommendationFeedback.AsNoTracking().Where(x => x.BusinessNeedId == need)
            .Select(x => new { x.RecommendedCompanyId, x.FirstRecommendedAt, x.SeenAt, x.DismissedAt }).ToListAsync(ct))
        .ToDictionary(x => x.RecommendedCompanyId, x => new RecommendationFeedbackState(x.FirstRecommendedAt, x.SeenAt, x.DismissedAt));

    public async Task<int> RecordRecommendedAsync(Guid need, IReadOnlyCollection<Guid> companies, DateTimeOffset now, CancellationToken ct)
    {
        if (companies.Count == 0) return 0;
        db.ChangeTracker.Clear();
        var known = await db.NeedRecommendationFeedback.AsNoTracking().Where(x => x.BusinessNeedId == need && companies.Contains(x.RecommendedCompanyId))
            .Select(x => x.RecommendedCompanyId).ToListAsync(ct);
        var fresh = companies.Except(known).ToArray();
        foreach (var company in fresh) db.NeedRecommendationFeedback.Add(NeedRecommendationFeedbackRules.Create(need, company, now));
        try { await db.SaveChangesAsync(ct); return fresh.Length; }
        catch (DbUpdateException error) when (PostgresFailure.IsRecommendationRace(error)) { return 0; /* Recorded (and announced) concurrently. */ }
        finally { db.ChangeTracker.Clear(); }
    }

    public async Task<int> MarkSeenAsync(Guid need, IReadOnlyCollection<Guid> companies, DateTimeOffset now, CancellationToken ct)
    {
        db.ChangeTracker.Clear();
        var unseen = await db.NeedRecommendationFeedback.Where(x => x.BusinessNeedId == need &&
            companies.Contains(x.RecommendedCompanyId) && x.SeenAt == null).ToListAsync(ct);
        foreach (var feedback in unseen) feedback.MarkSeen(now);
        try { await db.SaveChangesAsync(ct); return unseen.Count; }
        finally { db.ChangeTracker.Clear(); }
    }

    public async Task SetDismissedAsync(Guid need, Guid company, bool dismissed, DateTimeOffset now, CancellationToken ct)
    {
        if (!await db.Companies.AsNoTracking().AnyAsync(x => x.CompanyId == company, ct))
            throw new RequestFailure(404, "RECOMMENDED_COMPANY_NOT_FOUND");
        db.ChangeTracker.Clear();
        try
        {
            var feedback = await db.NeedRecommendationFeedback.SingleOrDefaultAsync(x => x.BusinessNeedId == need && x.RecommendedCompanyId == company, ct);
            if (feedback is null)
            {
                if (!dismissed) return;
                db.NeedRecommendationFeedback.Add(feedback = NeedRecommendationFeedbackRules.Create(need, company, now));
            }
            if (dismissed) feedback.Dismiss(now); else feedback.Restore();
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException error) when (PostgresFailure.IsRecommendationRace(error)) { throw new RequestFailure(409, "RECOMMENDATION_FEEDBACK_CONFLICT"); }
        finally { db.ChangeTracker.Clear(); }
    }

    public async Task<PagedResult<BusinessNeed>> OwnScopedNeedsAsync(Guid company, Guid tenant, Pagination page, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var query = db.BusinessNeeds.AsNoTracking().Where(x => x.CompanyId == company && x.Status == BusinessNeedStatus.ACTIVE && x.ExpiresAt > now &&
            x.Scopes.Any(s => s.TenantId == tenant));
        var total = await query.CountAsync(ct);
        var items = await query.Include(x => x.Scopes).OrderByDescending(x => x.UpdatedAt).ThenBy(x => x.BusinessNeedId)
            .Skip(page.Offset).Take(page.PageSize).ToListAsync(ct);
        return new(items, page.Page, page.PageSize, total);
    }
}
