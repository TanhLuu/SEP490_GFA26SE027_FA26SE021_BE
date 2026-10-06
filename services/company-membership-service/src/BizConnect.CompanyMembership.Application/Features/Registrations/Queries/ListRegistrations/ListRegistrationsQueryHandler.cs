using BizConnect.CompanyMembership.Application.Business;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Registrations.Queries.ListRegistrations;

public sealed class ListRegistrationsQueryHandler(RegistrationService registrations) : IRequestHandler<ListRegistrationsQuery, RegistrationPage>
{
    public Task<RegistrationPage> Handle(ListRegistrationsQuery request, CancellationToken cancellationToken)
        => registrations.ListAsync(request.Status, request.Search, request.PageNumber, request.PageSize, cancellationToken);
}
