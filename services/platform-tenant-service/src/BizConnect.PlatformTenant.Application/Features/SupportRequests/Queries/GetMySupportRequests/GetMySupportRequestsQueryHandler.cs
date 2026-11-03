using MediatR;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;

using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.GetMySupportRequests;
public sealed class GetMySupportRequestsQueryHandler(IPlatformListStore service) : IRequestHandler<GetMySupportRequestsQuery, PagedResponse<AssociationRegistrationListItemResponse>>
{
    public async Task<PagedResponse<AssociationRegistrationListItemResponse>> Handle(GetMySupportRequestsQuery request, CancellationToken cancellationToken)
    {
        PaginationRules.Page(request.Page, request.PageSize);
        return await service.GetMyRegistrationsAsync(request.AccountId, request.Page, request.PageSize, cancellationToken);
    }
}
