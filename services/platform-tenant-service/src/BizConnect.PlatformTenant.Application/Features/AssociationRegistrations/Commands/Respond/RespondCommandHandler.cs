using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AssociationRegistrations.Commands.Respond;

public sealed class RespondCommandHandler(IAssociationRegistrationService service)
    : IRequestHandler<RespondCommand, AssociationRegistrationResponse>
{
    public Task<AssociationRegistrationResponse> Handle(RespondCommand request, CancellationToken cancellationToken) =>
        service.RespondToInformationRequestAsync(request.RegistrationId, request.InformationRequestId, request.Request, cancellationToken);
}
