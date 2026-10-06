using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminTenantOperations.Queries.GetQuotaOverrides;

public sealed class GetQuotaOverridesQueryHandler(ITenantOperationsService service)
    : IRequestHandler<GetQuotaOverridesQuery, IReadOnlyList<TenantQuotaOverrideResponse>>
{
    public Task<IReadOnlyList<TenantQuotaOverrideResponse>> Handle(GetQuotaOverridesQuery request, CancellationToken cancellationToken) =>
        service.GetQuotaOverridesAsync(request.TenantId, cancellationToken);
}
