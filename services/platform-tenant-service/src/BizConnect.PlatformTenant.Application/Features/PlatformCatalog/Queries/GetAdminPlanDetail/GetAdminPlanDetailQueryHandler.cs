using MediatR;

using static BizConnect.PlatformTenant.Application.Features.PlatformCatalog.PlatformCatalogRules;
using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Queries.GetAdminPlanDetail;
public sealed class GetAdminPlanDetailQueryHandler(IPlanCatalogStore planStore) : IRequestHandler<GetAdminPlanDetailQuery, PlatformPlanDetailResponse>
{
    public async Task<PlatformPlanDetailResponse> Handle(GetAdminPlanDetailQuery message, CancellationToken ct)
    {
        Guid planId = message.PlanId;
        return MapPlanDetail(await planStore.GetPlanWithVersionsAsync(planId, ct) ?? throw new NotFoundException($"Platform plan '{planId}' was not found."));
    }
}
