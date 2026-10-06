using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AssociationRegistrations.Queries.GetMine;

public sealed class GetMineQueryHandler(IAssociationRegistrationService service)
    : IRequestHandler<GetMineQuery, IReadOnlyList<AssociationRegistrationListItemResponse>>
{
    public Task<IReadOnlyList<AssociationRegistrationListItemResponse>> Handle(GetMineQuery request, CancellationToken cancellationToken) =>
        service.GetMineAsync(cancellationToken);
}
