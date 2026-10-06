using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AssociationRegistrations.Commands.Withdraw;

public sealed class WithdrawCommandHandler(IAssociationRegistrationService service)
    : IRequestHandler<WithdrawCommand, AssociationRegistrationResponse>
{
    public Task<AssociationRegistrationResponse> Handle(WithdrawCommand request, CancellationToken cancellationToken) =>
        service.WithdrawAsync(request.RegistrationId, request.Request, cancellationToken);
}
