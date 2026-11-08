using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Stores;

public sealed class EngagementFlagStore(InsightsAuditDbContext db) : IEngagementFlagStore, IEngagementTrainingSource
{
    public async Task<IReadOnlyDictionary<Guid, MemberEngagementFlag>> LatestAsync(Guid tenant, CancellationToken ct) =>
        (await db.MemberEngagementFlags.AsNoTracking().Where(x => x.TenantId == tenant)
            .GroupBy(x => x.CompanyId).Select(g => g.OrderByDescending(x => x.PeriodDate).First()).ToArrayAsync(ct))
        .ToDictionary(x => x.CompanyId);

    public Task<MemberEngagementFlag?> LatestForAsync(Guid tenant, Guid company, CancellationToken ct) =>
        db.MemberEngagementFlags.AsNoTracking().Where(x => x.TenantId == tenant && x.CompanyId == company)
            .OrderByDescending(x => x.PeriodDate).FirstOrDefaultAsync(ct);

    public Task<EngagementEvaluation?> LastEvaluationAsync(Guid tenant, CancellationToken ct) =>
        db.EngagementEvaluations.AsNoTracking().Where(x => x.TenantId == tenant).OrderByDescending(x => x.PeriodDate).FirstOrDefaultAsync(ct);

    public async Task SaveAsync(EngagementEvaluation evaluation, IReadOnlyList<MemberEngagementFlag> flags, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // Serialize runs of one association; a rerun the same day replaces that day's evaluation (flags cascade).
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(hashtextextended({0}, 0))", ["engagement-evaluation:" + evaluation.TenantId], ct);
        await db.EngagementEvaluations.Where(x => x.TenantId == evaluation.TenantId && x.PeriodDate == evaluation.PeriodDate).ExecuteDeleteAsync(ct);
        db.EngagementEvaluations.Add(evaluation);
        db.MemberEngagementFlags.AddRange(flags);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public Task MarkAlertedAsync(IReadOnlyList<Guid> flagIds, DateTimeOffset at, CancellationToken ct) =>
        db.MemberEngagementFlags.Where(x => flagIds.Contains(x.FlagId)).ExecuteUpdateAsync(s => s.SetProperty(x => x.AlertedAt, at), ct);

    public async Task<IReadOnlyList<MemberEngagementFlag>> FlagsAsync(IReadOnlyList<Guid> tenants, DateOnly since, CancellationToken ct) =>
        await db.MemberEngagementFlags.AsNoTracking().Where(x => tenants.Contains(x.TenantId) && x.PeriodDate >= since).ToArrayAsync(ct);

    public async Task<IReadOnlyList<(Guid TenantId, DateOnly Day)>> EvaluationDaysAsync(IReadOnlyList<Guid> tenants, DateOnly since, CancellationToken ct) =>
        (await db.EngagementEvaluations.AsNoTracking().Where(x => tenants.Contains(x.TenantId) && x.PeriodDate >= since)
            .Select(x => new { x.TenantId, x.PeriodDate }).ToArrayAsync(ct)).Select(x => (x.TenantId, x.PeriodDate)).ToArray();

    /// <summary>Associations Insights already holds member data for; the worker evaluates each of them.</summary>
    public async Task<IReadOnlyList<Guid>> KnownTenantsAsync(CancellationToken ct) =>
        await db.EngagementRisks.AsNoTracking().Select(x => x.TenantId)
            .Union(db.MetricSnapshots.AsNoTracking().Select(x => x.TenantId)).Distinct().ToArrayAsync(ct);
}
