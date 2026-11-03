using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.PagedLists.Queries.Mine;
public sealed class MineQueryHandler(IPlatformListStore service) : IRequestHandler<MineQuery, PagedResponse<AssociationRegistrationListItemResponse>>
{
    public async Task<PagedResponse<AssociationRegistrationListItemResponse>> Handle(MineQuery request, CancellationToken cancellationToken)
    {
        PagedListRules.Page(request.Page, request.PageSize);
        return await service.GetMyRegistrationsAsync(request.AccountId, request.Page, request.PageSize, cancellationToken);
    }
}
