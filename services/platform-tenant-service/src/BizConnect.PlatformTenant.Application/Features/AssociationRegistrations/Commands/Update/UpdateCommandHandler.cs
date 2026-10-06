using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AssociationRegistrations.Commands.Update;

public sealed class UpdateCommandHandler(IAssociationRegistrationService service)
    : IRequestHandler<UpdateCommand, AssociationRegistrationResponse>
{
    public Task<AssociationRegistrationResponse> Handle(UpdateCommand request, CancellationToken cancellationToken) =>
        service.UpdateAsync(request.RegistrationId, request.Request, cancellationToken);
}
