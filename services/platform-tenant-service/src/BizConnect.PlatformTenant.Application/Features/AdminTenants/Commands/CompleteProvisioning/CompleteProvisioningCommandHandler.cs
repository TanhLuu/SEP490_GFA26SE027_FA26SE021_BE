using BizConnect.PlatformTenant.Application.Integration;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminTenants.Commands.CompleteProvisioning;

public sealed class CompleteProvisioningCommandHandler(ITenantProvisioningService service)
    : IRequestHandler<CompleteProvisioningCommand, TenantActivationResult>
{
    public Task<TenantActivationResult> Handle(CompleteProvisioningCommand request, CancellationToken cancellationToken) =>
        service.CompleteAsync(request.TenantId, cancellationToken);
}
