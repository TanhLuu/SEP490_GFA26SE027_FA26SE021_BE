using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminAssociationRegistrations.Commands.Reject;

public sealed class RejectCommandHandler(IAssociationRegistrationService service)
    : IRequestHandler<RejectCommand, AssociationRegistrationResponse>
{
    public Task<AssociationRegistrationResponse> Handle(RejectCommand request, CancellationToken cancellationToken) =>
        service.RejectAsync(request.RegistrationId, request.Request, cancellationToken);
}
