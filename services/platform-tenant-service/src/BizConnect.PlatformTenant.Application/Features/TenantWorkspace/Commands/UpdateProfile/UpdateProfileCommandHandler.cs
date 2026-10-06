using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Commands.UpdateProfile;

public sealed class UpdateProfileCommandHandler(ITenantWorkspaceService service)
    : IRequestHandler<UpdateProfileCommand, TenantProfileResponse>
{
    public Task<TenantProfileResponse> Handle(UpdateProfileCommand request, CancellationToken cancellationToken) =>
        service.UpdateProfileAsync(request.TenantId, request.Request, cancellationToken);
}
