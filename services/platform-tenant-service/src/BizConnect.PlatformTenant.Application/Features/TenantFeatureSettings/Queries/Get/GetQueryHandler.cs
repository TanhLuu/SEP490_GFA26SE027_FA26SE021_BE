using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantFeatureSettings.Queries.Get;

public sealed class GetQueryHandler(ITenantOperationsService service)
    : IRequestHandler<GetQuery, EffectiveEntitlementsResponse>
{
    public Task<EffectiveEntitlementsResponse> Handle(GetQuery request, CancellationToken cancellationToken) =>
        service.GetFeatureSettingsAsync(request.TenantId, cancellationToken);
}
