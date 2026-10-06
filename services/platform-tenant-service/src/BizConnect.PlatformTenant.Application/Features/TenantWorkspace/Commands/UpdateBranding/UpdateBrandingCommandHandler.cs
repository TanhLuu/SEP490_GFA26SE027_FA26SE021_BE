using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Commands.UpdateBranding;

public sealed class UpdateBrandingCommandHandler(ITenantWorkspaceService service)
    : IRequestHandler<UpdateBrandingCommand, TenantBrandingResponse>
{
    public Task<TenantBrandingResponse> Handle(UpdateBrandingCommand request, CancellationToken cancellationToken) =>
        service.UpdateBrandingAsync(request.TenantId, request.Request, cancellationToken);
}
