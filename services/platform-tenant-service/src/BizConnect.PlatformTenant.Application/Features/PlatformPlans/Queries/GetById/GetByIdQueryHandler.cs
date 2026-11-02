using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AiAdministration;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using MediatR;
using static BizConnect.PlatformTenant.Application.Features.PlatformCatalog.PlatformCatalogRules;

namespace BizConnect.PlatformTenant.Application.Features.PlatformPlans.Queries.GetById;
public sealed class GetByIdQueryHandler(IPlanCatalogStore planStore) : IRequestHandler<GetByIdQuery, PlatformPlanDetailResponse>
{
    public async Task<PlatformPlanDetailResponse> Handle(GetByIdQuery message, CancellationToken token)
    {
        Guid planId = message.PlanId;
        CancellationToken cancellationToken = token;
        var plan = await planStore.GetActivePlanWithVersionsAsync(planId, cancellationToken) ?? throw new NotFoundException($"Active platform plan '{planId}' was not found.");
        return MapPlanDetail(plan);
    }
}
