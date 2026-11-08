using BizConnect.InsightsAudit.Application.Common;
using BizConnect.InsightsAudit.Domain.Rules;
using MediatR;

namespace BizConnect.InsightsAudit.Application.Features.MemberEngagement.Queries.GetEngagementTrainingData;

public sealed class GetEngagementTrainingDataQueryHandler(ICurrentActor actor, IEngagementTenantSettingsStore settings,
    IEngagementTrainingSource source, TimeProvider clock) : IRequestHandler<GetEngagementTrainingDataQuery, EngagementTrainingDataView>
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
        var rows = EngagementTrainingData.Build(await source.FlagsAsync(tenants, since, ct), await source.EvaluationDaysAsync(tenants, since, ct), today);
        return new(rows.Count, rows.Select(r => r.CompanyKey).Distinct().Count(), rows.Count(r => r.NonRenewal == 1), tenants.Count,
            EngagementTrainingData.Csv(rows));
    }
}
