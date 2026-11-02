using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AiAdministration;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using MediatR;
using static BizConnect.PlatformTenant.Application.Features.PlatformCatalog.PlatformCatalogRules;

namespace BizConnect.PlatformTenant.Application.Features.PlatformPlans.Queries.Get;
public sealed class GetQueryHandler(IPlanCatalogStore planStore, TimeProvider timeProvider, BizConnect.Caching.IReadCache? cache = null) : IRequestHandler<GetQuery, IReadOnlyList<PlatformPlanListItemResponse>>
{
    public async Task<IReadOnlyList<PlatformPlanListItemResponse>> Handle(GetQuery message, CancellationToken token)
    {
        CancellationToken cancellationToken = token;
        return cache is null ? await ApplicantPlansSource(cancellationToken) : await cache.ReadAsync("platform", "public-plans", "active", 30, ApplicantPlansSource, cancellationToken);
    }

    private async Task<IReadOnlyList<PlatformPlanListItemResponse>> ApplicantPlansSource(CancellationToken cancellationToken)
    {
        var plans = await planStore.GetActivePlansWithVersionsAsync(cancellationToken);
        var now = timeProvider.GetUtcNow();
        return plans.OrderBy(plan => plan.Code).Select(plan => new PlatformPlanListItemResponse(plan.PlanId, plan.Code, plan.Name, plan.Description, plan.Status, plan.Versions.Where(version => version.EffectiveFrom <= now && (!version.EffectiveTo.HasValue || version.EffectiveTo > now)).OrderByDescending(version => version.VersionNo).Select(MapVersionSummary).ToArray())).ToArray();
    }
}
