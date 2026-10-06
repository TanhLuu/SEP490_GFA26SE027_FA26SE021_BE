using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.GetUsage;

public sealed class GetUsageQueryHandler(ITenantOperationsService service)
    : IRequestHandler<GetUsageQuery, IReadOnlyList<TenantUsageResponse>>
{
    public Task<IReadOnlyList<TenantUsageResponse>> Handle(GetUsageQuery request, CancellationToken cancellationToken) =>
        service.GetUsageAsync(request.TenantId, request.QuotaId, request.PeriodStart, request.PeriodEnd, cancellationToken);
}
