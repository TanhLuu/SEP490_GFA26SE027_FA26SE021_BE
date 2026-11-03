using MediatR;

using static BizConnect.PlatformTenant.Application.Features.PlatformCatalog.PlatformCatalogRules;
using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Queries.GetAvailablePlan;
public sealed class GetAvailablePlanQueryHandler(IPlanCatalogStore planStore) : IRequestHandler<GetAvailablePlanQuery, PlatformPlanDetailResponse>
{
    public async Task<PlatformPlanDetailResponse> Handle(GetAvailablePlanQuery message, CancellationToken cancellationToken)
    {
        Guid planId = message.PlanId;
        var plan = await planStore.GetActivePlanWithVersionsAsync(planId, cancellationToken) ?? throw new NotFoundException($"Active platform plan '{planId}' was not found.");
        return MapPlanDetail(plan);
    }
}
