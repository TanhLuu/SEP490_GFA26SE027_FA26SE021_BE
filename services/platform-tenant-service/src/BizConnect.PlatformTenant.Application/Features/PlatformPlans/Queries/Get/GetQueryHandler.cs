using BizConnect.PlatformTenant.Application.PlatformCatalog;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.PlatformPlans.Queries.Get;

public sealed class GetQueryHandler(IPlatformCatalogService service)
    : IRequestHandler<GetQuery, IReadOnlyList<PlatformPlanListItemResponse>>
{
    public Task<IReadOnlyList<PlatformPlanListItemResponse>> Handle(GetQuery request, CancellationToken cancellationToken) =>
        service.GetApplicantPlansAsync(cancellationToken);
}
