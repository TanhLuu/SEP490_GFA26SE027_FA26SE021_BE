using BizConnect.CompanyMembership.Application.Business;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Registrations.Commands.EditRegistration;

public sealed class EditRegistrationCommandHandler(RegistrationService registrations) : IRequestHandler<EditRegistrationCommand, RegistrationView>
{
    public Task<RegistrationView> Handle(EditRegistrationCommand request, CancellationToken cancellationToken)
        => registrations.EditAsync(request.RegistrationId, request.Input, cancellationToken);
}
