using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminTenantOperations.Commands.CreateFeatureOverride;

public sealed class CreateFeatureOverrideCommandHandler(ITenantOperationsService service)
    : IRequestHandler<CreateFeatureOverrideCommand, TenantFeatureOverrideResponse>
{
    public Task<TenantFeatureOverrideResponse> Handle(CreateFeatureOverrideCommand request, CancellationToken cancellationToken) =>
        service.CreateFeatureOverrideAsync(request.TenantId, request.Request, cancellationToken);
}
