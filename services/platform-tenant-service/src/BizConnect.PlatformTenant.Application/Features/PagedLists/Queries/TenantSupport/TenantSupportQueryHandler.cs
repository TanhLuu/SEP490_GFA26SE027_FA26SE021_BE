using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.PagedLists.Queries.TenantSupport;

public sealed class TenantSupportQueryHandler(IPlatformListQueries service)
    : IRequestHandler<TenantSupportQuery, PagedResponse<SupportRequestListItemResponse>>
{
    public Task<PagedResponse<SupportRequestListItemResponse>> Handle(TenantSupportQuery request, CancellationToken cancellationToken) =>
        service.GetSupportRequestsAsync(request.TenantId, request.Page, request.PageSize, cancellationToken);
}
