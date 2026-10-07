using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.PagedLists.Queries.AssociationDirectory;

public sealed class AssociationDirectoryQueryHandler(IPlatformListQueries service)
    : IRequestHandler<AssociationDirectoryQuery, PagedResponse<AssociationDirectoryItemResponse>>
{
    public Task<PagedResponse<AssociationDirectoryItemResponse>> Handle(AssociationDirectoryQuery request, CancellationToken cancellationToken) =>
        service.GetAssociationDirectoryAsync(request.Search, request.Page, request.PageSize, cancellationToken);
}
