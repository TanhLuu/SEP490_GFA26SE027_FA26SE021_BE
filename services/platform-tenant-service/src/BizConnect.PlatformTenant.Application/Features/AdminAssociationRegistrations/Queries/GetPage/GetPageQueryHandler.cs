using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminAssociationRegistrations.Queries.GetPage;

public sealed class GetPageQueryHandler(IAssociationRegistrationService service)
    : IRequestHandler<GetPageQuery, PagedResponse<AssociationRegistrationListItemResponse>>
{
    public Task<PagedResponse<AssociationRegistrationListItemResponse>> Handle(GetPageQuery request, CancellationToken cancellationToken) =>
        service.GetAdminPageAsync(request.Status, request.SubmittedFrom, request.SubmittedTo, request.Page, request.PageSize, cancellationToken);
}
