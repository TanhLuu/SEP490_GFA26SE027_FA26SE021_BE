using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Stores;

public sealed class EngagementFlagStore(InsightsAuditDbContext db) : IEngagementFlagStore, IEngagementTrainingSource
{
    public async Task<IReadOnlyDictionary<Guid, MemberEngagementFlag>> LatestAsync(Guid tenant, IReadOnlyCollection<Guid> companies, CancellationToken ct) =>
        (await db.LatestEngagementFlags(tenant, companies).ToArrayAsync(ct)).ToDictionary(x => x.CompanyId);

    public Task<MemberEngagementFlag?> LatestForAsync(Guid tenant, Guid company, CancellationToken ct) =>
        db.MemberEngagementFlags.AsNoTracking().Where(x => x.TenantId == tenant && x.CompanyId == company)
            .OrderByDescending(x => x.PeriodDate).FirstOrDefaultAsync(ct);

    public Task<EngagementEvaluation?> LastEvaluationAsync(Guid tenant, CancellationToken ct) =>
        db.EngagementEvaluations.AsNoTracking().Where(x => x.TenantId == tenant).OrderByDescending(x => x.PeriodDate).FirstOrDefaultAsync(ct);

    public async Task SaveAsync(EngagementEvaluation evaluation, IReadOnlyList<MemberEngagementFlag> flags, IReadOnlySet<Guid> skipped, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // Serialize runs of one association; a rerun the same day replaces that day's evaluation (flags cascade).
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(hashtextextended({0}, 0))", ["engagement-evaluation:" + evaluation.TenantId], ct);
        var day = db.EngagementEvaluations.Where(x => x.TenantId == evaluation.TenantId && x.PeriodDate == evaluation.PeriodDate);
        MemberEngagementFlag[] retained = skipped.Count == 0 ? [] : await db.MemberEngagementFlags.AsNoTracking()
            .Where(x => x.TenantId == evaluation.TenantId && x.PeriodDate == evaluation.PeriodDate && skipped.Contains(x.CompanyId))
            .ToArrayAsync(ct);
        foreach (var flag in retained) flag.EvaluationId = evaluation.EvaluationId;
        await day.ExecuteDeleteAsync(ct);
        // A member refreshed alone today hangs on an earlier evaluation; the day's flags are rewritten here either way.
        await db.MemberEngagementFlags.Where(x => x.TenantId == evaluation.TenantId && x.PeriodDate == evaluation.PeriodDate).ExecuteDeleteAsync(ct);
        db.EngagementEvaluations.Add(evaluation);
        db.MemberEngagementFlags.AddRange(flags.Concat(retained));
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task<bool> ReplaceMemberAsync(MemberEngagementFlag flag, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(hashtextextended({0}, 0))", ["engagement-evaluation:" + flag.TenantId], ct);
        var evaluation = await db.EngagementEvaluations.Where(x => x.TenantId == flag.TenantId).OrderByDescending(x => x.PeriodDate).FirstOrDefaultAsync(ct);
        if (evaluation is null)
            return false;
        flag.EvaluationId = evaluation.EvaluationId;
        await db.MemberEngagementFlags.Where(x => x.TenantId == flag.TenantId && x.CompanyId == flag.CompanyId && x.PeriodDate == flag.PeriodDate)
            .ExecuteDeleteAsync(ct);
        db.MemberEngagementFlags.Add(flag);
        await db.SaveChangesAsync(ct);
        if (evaluation.PeriodDate == flag.PeriodDate)
        {
            // Keep today's totals true to its flags; an earlier day's totals are history and stay as they were.
            var counts = await db.MemberEngagementFlags.AsNoTracking().Where(x => x.EvaluationId == evaluation.EvaluationId)
                .GroupBy(x => x.Classification).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
            evaluation.NeedsAttention = counts.Where(c => c.Key == EngagementClassification.NEEDS_ATTENTION).Sum(c => c.Count);
            evaluation.InsufficientData = counts.Where(c => c.Key == EngagementClassification.INSUFFICIENT_DATA).Sum(c => c.Count);
            await db.SaveChangesAsync(ct);
        }
        await tx.CommitAsync(ct);
        return true;
    }

    public Task MarkAlertedAsync(IReadOnlyList<Guid> flagIds, DateTimeOffset at, CancellationToken ct) =>
        db.MemberEngagementFlags.Where(x => flagIds.Contains(x.FlagId)).ExecuteUpdateAsync(s => s.SetProperty(x => x.AlertedAt, at), ct);

    public async Task<IReadOnlyList<MemberEngagementFlag>> FlagsAsync(IReadOnlyList<Guid> tenants, DateOnly since, CancellationToken ct) =>
        await db.MemberEngagementFlags.AsNoTracking().Where(x => tenants.Contains(x.TenantId) && x.PeriodDate >= since).ToArrayAsync(ct);

    /// <summary>Associations Insights already holds member data for; the worker evaluates each of them.</summary>
    public async Task<IReadOnlyList<Guid>> KnownTenantsAsync(CancellationToken ct) =>
        await db.MetricSnapshots.AsNoTracking().Select(x => x.TenantId).Distinct().ToArrayAsync(ct);
}

public static class EngagementFlagQueries
{
    /// <summary>
    /// The latest flag of each given member: one index lookup (tenant, company, period) per member instead of ranking the
    /// association's whole history, which grows by one row per member every day.
    /// </summary>
    public static IQueryable<MemberEngagementFlag> LatestEngagementFlags(this InsightsAuditDbContext db, Guid tenant, IReadOnlyCollection<Guid> companies)
    {
        var ids = companies.Distinct().ToArray();
        return db.MemberEngagementFlags.FromSqlInterpolated($@"
            SELECT latest.* FROM unnest({ids}::uuid[]) AS member(company_id)
            CROSS JOIN LATERAL (
                SELECT f.* FROM member_engagement_flags f
                WHERE f.tenant_id = {tenant} AND f.company_id = member.company_id
                ORDER BY f.period_date DESC LIMIT 1) AS latest").AsNoTracking();
    }
}
