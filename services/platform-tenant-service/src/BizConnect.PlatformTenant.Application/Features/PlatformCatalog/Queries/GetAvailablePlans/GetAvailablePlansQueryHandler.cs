using BizConnect.Caching;
using MediatR;

using static BizConnect.PlatformTenant.Application.Features.PlatformCatalog.PlatformCatalogRules;

namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Queries.GetAvailablePlans;
public sealed class GetAvailablePlansQueryHandler(IPlanCatalogStore planStore, TimeProvider timeProvider, IReadCache? cache = null) : IRequestHandler<GetAvailablePlansQuery, IReadOnlyList<PlatformPlanListItemResponse>>
{
    public async Task<IReadOnlyList<PlatformPlanListItemResponse>> Handle(GetAvailablePlansQuery message, CancellationToken cancellationToken)
    {
        return cache is null ? await ApplicantPlansSource(cancellationToken) : await cache.ReadAsync("platform", "public-plans", "active", 30, ApplicantPlansSource, cancellationToken);
    }

    private async Task<IReadOnlyList<PlatformPlanListItemResponse>> ApplicantPlansSource(CancellationToken cancellationToken)
    {
        var plans = await planStore.GetActivePlansWithVersionsAsync(cancellationToken);
        var now = timeProvider.GetUtcNow();
        return plans.Select(plan => new PlatformPlanListItemResponse(plan.PlanId, plan.Code, plan.Name, plan.Description, plan.Status, plan.Versions.Where(version => version.EffectiveFrom <= now && (!version.EffectiveTo.HasValue || version.EffectiveTo > now)).OrderByDescending(version => version.VersionNo).Select(MapVersionSummary).ToArray()))
            .OrderBy(plan => plan.Versions.FirstOrDefault()?.PriceAmount ?? decimal.MaxValue).ThenBy(plan => plan.Name).ToArray();
    }
}
