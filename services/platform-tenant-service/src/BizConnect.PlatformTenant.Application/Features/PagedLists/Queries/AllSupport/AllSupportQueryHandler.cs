using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.PagedLists.Queries.AllSupport;

public sealed class AllSupportQueryHandler(IPlatformListQueries service)
    : IRequestHandler<AllSupportQuery, PagedResponse<SupportRequestListItemResponse>>
{
    public Task<PagedResponse<SupportRequestListItemResponse>> Handle(AllSupportQuery request, CancellationToken cancellationToken) =>
        service.GetSupportRequestsAsync(request.TenantId, request.Page, request.PageSize, cancellationToken, request.Filter);
}
