using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminTenantOperations.Queries.GetFeatureOverrides;

public sealed class GetFeatureOverridesQueryHandler(ITenantOperationsService service)
    : IRequestHandler<GetFeatureOverridesQuery, IReadOnlyList<TenantFeatureOverrideResponse>>
{
    public Task<IReadOnlyList<TenantFeatureOverrideResponse>> Handle(GetFeatureOverridesQuery request, CancellationToken cancellationToken) =>
        service.GetFeatureOverridesAsync(request.TenantId, cancellationToken);
}
