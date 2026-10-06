using BizConnect.CompanyMembership.Application.Business;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Registrations.Queries.GetRegistration;

public sealed class GetRegistrationQueryHandler(RegistrationService registrations) : IRequestHandler<GetRegistrationQuery, RegistrationView>
{
    public Task<RegistrationView> Handle(GetRegistrationQuery request, CancellationToken cancellationToken)
        => registrations.GetAsync(request.RegistrationId, request.Admin, cancellationToken);
}
