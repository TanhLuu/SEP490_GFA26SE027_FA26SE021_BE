using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Queries.GetProfile;

public sealed class GetProfileQueryHandler(ITenantWorkspaceService service)
    : IRequestHandler<GetProfileQuery, TenantProfileResponse>
{
    public Task<TenantProfileResponse> Handle(GetProfileQuery request, CancellationToken cancellationToken) =>
        service.GetProfileAsync(request.TenantId, cancellationToken);
}
