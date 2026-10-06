using BizConnect.CompanyMembership.Application.Business;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Registrations.Commands.CreateRegistration;

public sealed class CreateRegistrationCommandHandler(RegistrationService registrations) : IRequestHandler<CreateRegistrationCommand, RegistrationView>
{
    public Task<RegistrationView> Handle(CreateRegistrationCommand request, CancellationToken cancellationToken)
        => registrations.CreateAsync(request.Input, cancellationToken);
}
