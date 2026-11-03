using MediatR;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;

using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.GetAdminSupportRequests;
public sealed class GetAdminSupportRequestsQueryHandler(IPlatformListStore service) : IRequestHandler<GetAdminSupportRequestsQuery, PagedResponse<SupportRequestListItemResponse>>
{
    public async Task<PagedResponse<SupportRequestListItemResponse>> Handle(GetAdminSupportRequestsQuery request, CancellationToken cancellationToken)
    {
        PaginationRules.Page(request.Page, request.PageSize);
        if (request.TenantId is { } tenant && !await service.TenantExistsAsync(tenant, cancellationToken))
            throw new NotFoundException("Tenant was not found.");
        SupportRequestListRules.Validate(request.Filter);
        return await service.GetSupportRequestsAsync(request.TenantId, request.Page, request.PageSize, cancellationToken, request.Filter);
    }
}
