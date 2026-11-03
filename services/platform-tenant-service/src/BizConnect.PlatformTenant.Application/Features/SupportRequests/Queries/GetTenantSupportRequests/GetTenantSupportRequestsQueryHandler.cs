using MediatR;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;

using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.GetTenantSupportRequests;
public sealed class GetTenantSupportRequestsQueryHandler(IPlatformListStore service) : IRequestHandler<GetTenantSupportRequestsQuery, PagedResponse<SupportRequestListItemResponse>>
{
    public async Task<PagedResponse<SupportRequestListItemResponse>> Handle(GetTenantSupportRequestsQuery request, CancellationToken cancellationToken)
    {
        PaginationRules.Page(request.Page, request.PageSize);
        if (request.TenantId is { } tenant && !await service.TenantExistsAsync(tenant, cancellationToken))
            throw new NotFoundException("Tenant was not found.");
        return await service.GetSupportRequestsAsync(request.TenantId, request.Page, request.PageSize, cancellationToken);
    }
}
