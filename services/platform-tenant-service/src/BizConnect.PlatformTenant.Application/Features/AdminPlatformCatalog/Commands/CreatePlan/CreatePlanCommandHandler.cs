using BizConnect.PlatformTenant.Application.PlatformCatalog;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminPlatformCatalog.Commands.CreatePlan;

public sealed class CreatePlanCommandHandler(IPlatformCatalogService service)
    : IRequestHandler<CreatePlanCommand, PlatformPlanResponse>
{
    public Task<PlatformPlanResponse> Handle(CreatePlanCommand request, CancellationToken cancellationToken) =>
        service.CreatePlanAsync(request.Request, cancellationToken);
}
