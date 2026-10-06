using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminTenants.Queries.GetPage;

public sealed class GetPageQueryHandler(ITenantOnboardingService service)
    : IRequestHandler<GetPageQuery, PagedResponse<TenantSummaryResponse>>
{
    public Task<PagedResponse<TenantSummaryResponse>> Handle(GetPageQuery request, CancellationToken cancellationToken) =>
        service.GetTenantsAsync(request.Status, request.Page, request.PageSize, cancellationToken);
}
