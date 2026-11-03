using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.PagedLists.Queries.AssociationDirectory;
public sealed class AssociationDirectoryQueryHandler(IPlatformListStore service) : IRequestHandler<AssociationDirectoryQuery, PagedResponse<AssociationDirectoryItemResponse>>
{
    public async Task<PagedResponse<AssociationDirectoryItemResponse>> Handle(AssociationDirectoryQuery request, CancellationToken cancellationToken)
    {
        PagedListRules.Page(request.Page, request.PageSize);
        PagedListRules.Search(request.Search);
        return await service.GetAssociationDirectoryAsync(request.Search, request.Page, request.PageSize, cancellationToken);
    }
}
