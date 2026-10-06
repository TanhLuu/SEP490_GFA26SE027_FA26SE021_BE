using BizConnect.CompanyMembership.Application.Business;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Registrations.Commands.TransitionRegistration;

public sealed class TransitionRegistrationCommandHandler(RegistrationService registrations) : IRequestHandler<TransitionRegistrationCommand, RegistrationView>
{
    public Task<RegistrationView> Handle(TransitionRegistrationCommand request, CancellationToken cancellationToken)
        => registrations.TransitionAsync(request.RegistrationId, request.Target, request.Input, request.Admin, request.Resubmit, cancellationToken);
}
