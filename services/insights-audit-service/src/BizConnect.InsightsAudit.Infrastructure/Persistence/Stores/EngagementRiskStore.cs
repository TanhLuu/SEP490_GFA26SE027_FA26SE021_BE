using System.Text.Json;
using BizConnect.InsightsAudit.Application.Common;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.Domain.Rules;
using Microsoft.EntityFrameworkCore;
using static BizConnect.InsightsAudit.Infrastructure.Persistence.Stores.StoreSupport;

namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Stores;

public sealed class EngagementRiskStore(InsightsAuditDbContext db, TimeProvider clock, ICurrentActor? currentActor = null) : IEngagementRiskStore
{
    private DateTimeOffset Now => Micro(clock.GetUtcNow());
    public async Task<EngagementDashboardPage> RisksAsync(Guid tenant,
        int page,
        int size,
        IReadOnlyList<EngagementMember> roster,
        CancellationToken ct,
        EngagementQuery? query = null)
    {
        ReportingRules.Page(page, size);
        var now = Now;
        var financial = currentActor?.Permissions.Contains("INSIGHTS_FINANCIAL_READ") == true;
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, ct);
        var scope = JsonSerializer.Serialize(new
        {
            version = MemberAssessmentContract.Version,
            facts = new
            {
                financialRead = financial
            }
        });
        var latest = await db.EngagementNarrativeJobs
            .AsNoTracking()
            .Where(x => x.TenantId == tenant
            && x.Status == EngagementJobStatus.SUCCEEDED
            && x.AssessmentJson != null
                && x.RationaleSource == RationaleSource.AI && EF.Functions.JsonContains(x.AssessmentJson, scope))
            .GroupBy(x => x.CompanyId).Select(g => g.OrderByDescending(x => x.CompletedAt).ThenByDescending(x => x.JobId).First()).ToArrayAsync(ct);
        var jobs = latest.ToDictionary(x => x.CompanyId);
        // Latest classification of each member (a member skipped in the last run keeps its previous flag).
        var flags = (await db.MemberEngagementFlags.AsNoTracking().Where(x => x.TenantId == tenant).GroupBy(x => x.CompanyId)
            .Select(g => g.OrderByDescending(x => x.PeriodDate).First()).ToArrayAsync(ct)).ToDictionary(x => x.CompanyId);
        var evaluation = await db.EngagementEvaluations.AsNoTracking().Where(x => x.TenantId == tenant).OrderByDescending(x => x.PeriodDate).FirstOrDefaultAsync(ct);
        var monthEarlier = evaluation is null ? null : await db.EngagementEvaluations.AsNoTracking()
            .Where(x => x.TenantId == tenant && x.PeriodDate <= evaluation.PeriodDate.AddDays(-28)).OrderByDescending(x => x.PeriodDate).FirstOrDefaultAsync(ct);
        var rows = roster.Select(member =>
        {
            jobs.TryGetValue(member.CompanyId, out var job);
            flags.TryGetValue(member.CompanyId, out var flag);
            var row = EngagementDashboard.Row(member, financial, MemberAssessmentContract.Read(job?.AssessmentJson), job);
            return row with
            {
                Flag = flag is not null && flag.MembershipId == member.MembershipId ? EngagementDashboard.Flag(flag) : null
            };
        }).ToArray();
        var ordered = EngagementDashboard.Apply(rows, query).ToArray();
        await tx.CommitAsync(ct);
        return new(ordered.Skip((page - 1) * size).Take(size).ToArray(), page, size, ordered.Length, now,
            EngagementDashboard.Summary(rows, evaluation, monthEarlier), EngagementFlagJson.Model(evaluation?.ModelJson));
    }

}
