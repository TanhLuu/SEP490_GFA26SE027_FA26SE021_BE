using MediatR;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;

namespace BizConnect.PlatformTenant.Application.Features.TenantProvisioning.Commands.CompleteTenantProvisioning;
public sealed class CompleteTenantProvisioningCommandHandler(TenantProvisioningActions actions) : IRequestHandler<CompleteTenantProvisioningCommand, TenantActivationResult>
{
    public Task<TenantActivationResult> Handle(CompleteTenantProvisioningCommand request, CancellationToken cancellationToken) => actions.CompleteTenantProvisioningAsync(request.TenantId, cancellationToken);
}
