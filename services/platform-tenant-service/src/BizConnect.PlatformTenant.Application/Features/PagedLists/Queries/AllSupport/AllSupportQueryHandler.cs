using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.PagedLists.Queries.AllSupport;
public sealed class AllSupportQueryHandler(IPlatformListStore service) : IRequestHandler<AllSupportQuery, PagedResponse<SupportRequestListItemResponse>>
{
    public async Task<PagedResponse<SupportRequestListItemResponse>> Handle(AllSupportQuery request, CancellationToken cancellationToken)
    {
        PagedListRules.Page(request.Page, request.PageSize);
        if (request.TenantId is { } tenant && !await service.TenantExistsAsync(tenant, cancellationToken))
            throw new BizConnect.PlatformTenant.Application.Common.NotFoundException("Tenant was not found.");
        PagedListRules.Support(request.Filter);
        return await service.GetSupportRequestsAsync(request.TenantId, request.Page, request.PageSize, cancellationToken, request.Filter);
    }
}
