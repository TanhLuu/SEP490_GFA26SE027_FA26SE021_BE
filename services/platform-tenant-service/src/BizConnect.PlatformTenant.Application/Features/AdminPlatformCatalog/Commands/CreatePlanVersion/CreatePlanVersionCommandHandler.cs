using BizConnect.PlatformTenant.Application.PlatformCatalog;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminPlatformCatalog.Commands.CreatePlanVersion;

public sealed class CreatePlanVersionCommandHandler(IPlatformCatalogService service)
    : IRequestHandler<CreatePlanVersionCommand, PlanVersionResponse>
{
    public Task<PlanVersionResponse> Handle(CreatePlanVersionCommand request, CancellationToken cancellationToken) =>
        service.CreatePlanVersionAsync(request.PlanId, request.Request, cancellationToken);
}
