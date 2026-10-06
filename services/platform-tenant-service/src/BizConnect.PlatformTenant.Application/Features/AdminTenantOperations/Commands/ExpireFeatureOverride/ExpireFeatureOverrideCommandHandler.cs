using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminTenantOperations.Commands.ExpireFeatureOverride;

public sealed class ExpireFeatureOverrideCommandHandler(ITenantOperationsService service)
    : IRequestHandler<ExpireFeatureOverrideCommand, TenantFeatureOverrideResponse>
{
    public Task<TenantFeatureOverrideResponse> Handle(ExpireFeatureOverrideCommand request, CancellationToken cancellationToken) =>
        service.ExpireFeatureOverrideAsync(request.TenantId, request.OverrideId, cancellationToken);
}
