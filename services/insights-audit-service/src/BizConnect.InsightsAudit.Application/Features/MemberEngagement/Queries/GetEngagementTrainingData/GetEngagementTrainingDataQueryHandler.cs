using BizConnect.InsightsAudit.Application.Common;
using BizConnect.InsightsAudit.Domain.Rules;
using MediatR;

namespace BizConnect.InsightsAudit.Application.Features.MemberEngagement.Queries.GetEngagementTrainingData;

public sealed class GetEngagementTrainingDataQueryHandler(ICurrentActor actor, IEngagementTenantSettingsStore settings,
    IEngagementTrainingSource source, TimeProvider clock, IEngagementRenewalOutcomes outcomes) : IRequestHandler<GetEngagementTrainingDataQuery, EngagementTrainingDataView>
{
    /// <summary>Two years of history at most.</summary>
    private const int HistoryDays = 730;

    public async Task<EngagementTrainingDataView> Handle(GetEngagementTrainingDataQuery request, CancellationToken ct)
    {
        InsightsAuthorization.RequireSuperAdmin(actor);
        var tenants = await settings.SharingTenantsAsync(ct);
        var today = EngagementFlagRules.PeriodDate(clock.GetUtcNow());
        if (tenants.Count == 0) return new(0, 0, 0, 0, EngagementTrainingData.Csv([]));
        var since = today.AddDays(-HistoryDays);
        var flags = await source.FlagsAsync(tenants, since, ct);
        var genuine = flags.Where(f => !EngagementTrainingData.IsDemo(f)).ToArray();
        var matureTenants = genuine.Where(f => f.PeriodDate <= today.AddDays(-45)).Select(f => f.TenantId).Distinct().ToArray();
        var paid = new List<EngagementRenewalOutcome>();
        foreach (var tenant in matureTenants)
            paid.AddRange(await outcomes.ReadAsync(tenant, clock.GetUtcNow().AddDays(-HistoryDays), clock.GetUtcNow(), ct));
        var rows = EngagementTrainingData.Build(genuine, paid, today);
        return new(rows.Count, rows.Select(r => r.CompanyKey).Distinct().Count(), rows.Count(r => r.NonRenewal == 1), tenants.Count,
            request.CountsOnly ? null : EngagementTrainingData.Csv(rows), flags.Count - genuine.Length,
            genuine.Count(f => f.PeriodDate > today.AddDays(-45)), ObservationDates: rows.Select(r => r.ObservedOn).Distinct().Count());
    }
}
