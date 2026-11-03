using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AiAdministration;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using MediatR;
using static BizConnect.PlatformTenant.Application.Features.PlatformCatalog.PlatformCatalogRules;

namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Queries.GetAdminPlanDetail;
public sealed class GetAdminPlanDetailQueryHandler(IPlanCatalogStore planStore) : IRequestHandler<GetAdminPlanDetailQuery, PlatformPlanDetailResponse>
{
    public async Task<PlatformPlanDetailResponse> Handle(GetAdminPlanDetailQuery message, CancellationToken token)
    {
        Guid planId = message.PlanId;
        CancellationToken ct = token;
        return MapPlanDetail(await planStore.GetPlanWithVersionsAsync(planId, ct) ?? throw new NotFoundException($"Platform plan '{planId}' was not found."));
    }
}
