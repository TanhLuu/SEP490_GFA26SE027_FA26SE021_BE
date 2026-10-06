using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AssociationRegistrations.Commands.Submit;

public sealed class SubmitCommandHandler(IAssociationRegistrationService service)
    : IRequestHandler<SubmitCommand, AssociationRegistrationResponse>
{
    public Task<AssociationRegistrationResponse> Handle(SubmitCommand request, CancellationToken cancellationToken) =>
        service.SubmitAsync(request.RegistrationId, cancellationToken);
}
