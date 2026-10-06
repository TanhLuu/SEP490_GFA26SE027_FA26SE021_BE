using BizConnect.PlatformTenant.Application.PlatformCatalog;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminPlatformCatalog.Queries.GetPlans;

public sealed class GetPlansQueryHandler(IPlatformCatalogService service)
    : IRequestHandler<GetPlansQuery, IReadOnlyList<PlatformPlanResponse>>
{
    public Task<IReadOnlyList<PlatformPlanResponse>> Handle(GetPlansQuery request, CancellationToken cancellationToken) =>
        service.GetPlansAsync(request.Status, cancellationToken);
}
