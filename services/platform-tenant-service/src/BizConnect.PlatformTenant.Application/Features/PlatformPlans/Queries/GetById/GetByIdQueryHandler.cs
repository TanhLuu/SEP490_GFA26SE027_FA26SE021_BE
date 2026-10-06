using BizConnect.PlatformTenant.Application.PlatformCatalog;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.PlatformPlans.Queries.GetById;

public sealed class GetByIdQueryHandler(IPlatformCatalogService service)
    : IRequestHandler<GetByIdQuery, PlatformPlanDetailResponse>
{
    public Task<PlatformPlanDetailResponse> Handle(GetByIdQuery request, CancellationToken cancellationToken) =>
        service.GetApplicantPlanAsync(request.PlanId, cancellationToken);
}
