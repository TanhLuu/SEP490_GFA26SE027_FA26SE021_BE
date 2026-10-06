using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminTenants.Queries.GetById;

public sealed class GetByIdQueryHandler(ITenantOnboardingService service)
    : IRequestHandler<GetByIdQuery, TenantDetailResponse>
{
    public Task<TenantDetailResponse> Handle(GetByIdQuery request, CancellationToken cancellationToken) =>
        service.GetTenantAsync(request.TenantId, cancellationToken);
}
