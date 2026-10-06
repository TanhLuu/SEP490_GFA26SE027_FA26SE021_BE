using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.GetEntitlements;

public sealed class GetEntitlementsQueryHandler(ITenantOperationsService service)
    : IRequestHandler<GetEntitlementsQuery, EffectiveEntitlementsResponse>
{
    public Task<EffectiveEntitlementsResponse> Handle(GetEntitlementsQuery request, CancellationToken cancellationToken) =>
        service.GetEffectiveFeaturesAsync(request.TenantId, cancellationToken);
}
