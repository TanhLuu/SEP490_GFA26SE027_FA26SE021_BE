using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.PagedLists.Queries.Mine;

public sealed class MineQueryHandler(IPlatformListQueries service)
    : IRequestHandler<MineQuery, PagedResponse<AssociationRegistrationListItemResponse>>
{
    public Task<PagedResponse<AssociationRegistrationListItemResponse>> Handle(MineQuery request, CancellationToken cancellationToken) =>
        service.GetMyRegistrationsAsync(request.AccountId, request.Page, request.PageSize, cancellationToken);
}
