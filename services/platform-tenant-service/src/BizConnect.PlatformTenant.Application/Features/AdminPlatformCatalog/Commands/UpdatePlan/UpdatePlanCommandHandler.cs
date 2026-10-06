using BizConnect.PlatformTenant.Application.PlatformCatalog;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminPlatformCatalog.Commands.UpdatePlan;

public sealed class UpdatePlanCommandHandler(IPlatformCatalogService service)
    : IRequestHandler<UpdatePlanCommand, PlatformPlanResponse>
{
    public Task<PlatformPlanResponse> Handle(UpdatePlanCommand request, CancellationToken cancellationToken) =>
        service.UpdatePlanAsync(request.PlanId, request.Request, cancellationToken);
}
