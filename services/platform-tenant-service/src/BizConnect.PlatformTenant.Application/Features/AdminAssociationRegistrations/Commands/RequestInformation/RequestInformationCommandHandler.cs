using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminAssociationRegistrations.Commands.RequestInformation;

public sealed class RequestInformationCommandHandler(IAssociationRegistrationService service)
    : IRequestHandler<RequestInformationCommand, AssociationRegistrationResponse>
{
    public Task<AssociationRegistrationResponse> Handle(RequestInformationCommand request, CancellationToken cancellationToken) =>
        service.RequestInformationAsync(request.RegistrationId, request.Request, cancellationToken);
}
