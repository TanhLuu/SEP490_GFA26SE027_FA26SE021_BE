using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AiAdministration;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using MediatR;
using static BizConnect.PlatformTenant.Application.Features.PlatformCatalog.PlatformCatalogRules;

namespace BizConnect.PlatformTenant.Application.Features.AdminPlatformCatalog.Queries.GetPlans;
public sealed class GetPlansQueryHandler(IPlanCatalogStore planStore) : IRequestHandler<GetPlansQuery, IReadOnlyList<PlatformPlanResponse>>
{
    public async Task<IReadOnlyList<PlatformPlanResponse>> Handle(GetPlansQuery message, CancellationToken token)
    {
        CatalogStatus? status = message.Status;
        CancellationToken cancellationToken = token;
        EnsureDefinedStatus(status);
        var plans = await planStore.GetPlansAsync(status, cancellationToken);
        return plans.OrderBy(plan => plan.Code).Select(MapPlan).ToArray();
    }
}
