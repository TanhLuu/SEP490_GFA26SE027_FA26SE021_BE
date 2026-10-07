using BizConnect.CompanyMembership.Application.Business;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Registrations.Queries.ListMyRegistrations;

public sealed class ListMyRegistrationsQueryHandler(RegistrationService registrations) : IRequestHandler<ListMyRegistrationsQuery, MyRegistrationPage>
{
    public Task<MyRegistrationPage> Handle(ListMyRegistrationsQuery request, CancellationToken cancellationToken)
        => registrations.MineAsync(request.Status, request.PageNumber, request.PageSize, cancellationToken);
}
