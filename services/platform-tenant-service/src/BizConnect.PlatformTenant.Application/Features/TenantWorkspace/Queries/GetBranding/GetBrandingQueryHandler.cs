using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Queries.GetBranding;

public sealed class GetBrandingQueryHandler(ITenantWorkspaceService service)
    : IRequestHandler<GetBrandingQuery, TenantBrandingResponse>
{
    public Task<TenantBrandingResponse> Handle(GetBrandingQuery request, CancellationToken cancellationToken) =>
        service.GetBrandingAsync(request.TenantId, cancellationToken);
}
