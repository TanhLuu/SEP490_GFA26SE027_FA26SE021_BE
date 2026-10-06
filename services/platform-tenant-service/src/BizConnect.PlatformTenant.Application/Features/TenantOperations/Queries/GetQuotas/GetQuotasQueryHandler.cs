using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.GetQuotas;

public sealed class GetQuotasQueryHandler(ITenantOperationsService service)
    : IRequestHandler<GetQuotasQuery, EffectiveQuotasResponse>
{
    public Task<EffectiveQuotasResponse> Handle(GetQuotasQuery request, CancellationToken cancellationToken) =>
        service.GetEffectiveQuotasAsync(request.TenantId, cancellationToken);
}
