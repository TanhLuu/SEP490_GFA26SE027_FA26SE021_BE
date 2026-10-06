using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Queries.GetAll;

public sealed class GetAllQueryHandler(SubscriptionService service)
    : IRequestHandler<GetAllQuery, PagedResponse<SubscriptionResponse>>
{
    public Task<PagedResponse<SubscriptionResponse>> Handle(GetAllQuery request, CancellationToken cancellationToken) =>
        service.GetPageAsync(request.TenantId, request.Page, request.PageSize, cancellationToken);
}
