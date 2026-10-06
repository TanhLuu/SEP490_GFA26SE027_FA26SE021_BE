using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AssociationRegistrations.Queries.GetById;

public sealed class GetByIdQueryHandler(IAssociationRegistrationService service)
    : IRequestHandler<GetByIdQuery, AssociationRegistrationResponse>
{
    public Task<AssociationRegistrationResponse> Handle(GetByIdQuery request, CancellationToken cancellationToken) =>
        service.GetMineByIdAsync(request.RegistrationId, cancellationToken);
}
