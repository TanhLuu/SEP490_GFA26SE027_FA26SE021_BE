using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminAssociationRegistrations.Queries.GetById;

public sealed class GetByIdQueryHandler(IAssociationRegistrationService service)
    : IRequestHandler<GetByIdQuery, AssociationRegistrationResponse>
{
    public Task<AssociationRegistrationResponse> Handle(GetByIdQuery request, CancellationToken cancellationToken) =>
        service.GetAdminByIdAsync(request.RegistrationId, cancellationToken);
}
