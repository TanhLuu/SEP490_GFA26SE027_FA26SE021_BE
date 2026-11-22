using MediatR;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;

using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.TenantSites.Queries.GetAssociationDirectory;
public sealed class GetAssociationDirectoryQueryHandler(IPlatformListStore service) : IRequestHandler<GetAssociationDirectoryQuery, PagedResponse<AssociationDirectoryItemResponse>>
{
    public async Task<PagedResponse<AssociationDirectoryItemResponse>> Handle(GetAssociationDirectoryQuery request, CancellationToken cancellationToken)
    {
        PaginationRules.Page(request.Page, request.PageSize);
        PaginationRules.Search(request.Search);
        return await service.GetAssociationDirectoryAsync(request.Search, request.Page, request.PageSize, cancellationToken);
    }
}
