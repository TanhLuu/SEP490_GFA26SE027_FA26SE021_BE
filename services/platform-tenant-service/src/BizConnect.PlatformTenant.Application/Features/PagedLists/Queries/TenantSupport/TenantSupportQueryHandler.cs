using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.PagedLists.Queries.TenantSupport;
public sealed class TenantSupportQueryHandler(IPlatformListStore service) : IRequestHandler<TenantSupportQuery, PagedResponse<SupportRequestListItemResponse>>
{
    public async Task<PagedResponse<SupportRequestListItemResponse>> Handle(TenantSupportQuery request, CancellationToken cancellationToken)
    {
        PagedListRules.Page(request.Page, request.PageSize);
        if (request.TenantId is { } tenant && !await service.TenantExistsAsync(tenant, cancellationToken))
            throw new BizConnect.PlatformTenant.Application.Common.NotFoundException("Tenant was not found.");
        return await service.GetSupportRequestsAsync(request.TenantId, request.Page, request.PageSize, cancellationToken);
    }
}
