using MediatR;
using BizConnect.PlatformTenant.Domain.Enums;

using static BizConnect.PlatformTenant.Application.Features.PlatformCatalog.PlatformCatalogRules;

namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Queries.GetPlans;
public sealed class GetPlansQueryHandler(IPlanCatalogStore planStore) : IRequestHandler<GetPlansQuery, IReadOnlyList<PlatformPlanResponse>>
{
    public async Task<IReadOnlyList<PlatformPlanResponse>> Handle(GetPlansQuery message, CancellationToken cancellationToken)
    {
        CatalogStatus? status = message.Status;
        EnsureDefinedStatus(status);
        var plans = await planStore.GetPlansAsync(status, cancellationToken);
        return plans.Select(MapPlan).OrderBy(plan => plan.Configuration?.PriceAmount ?? decimal.MaxValue).ThenBy(plan => plan.Name).ToArray();
    }
}
