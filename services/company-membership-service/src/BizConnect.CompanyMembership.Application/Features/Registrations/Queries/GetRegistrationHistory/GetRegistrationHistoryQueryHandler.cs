using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Registrations.Queries.GetRegistrationHistory;

public sealed class GetRegistrationHistoryQueryHandler(RegistrationService registrations) : IRequestHandler<GetRegistrationHistoryQuery, IReadOnlyList<BusinessRegistrationHistory>>
{
    public Task<IReadOnlyList<BusinessRegistrationHistory>> Handle(GetRegistrationHistoryQuery request, CancellationToken cancellationToken)
        => registrations.HistoryAsync(request.RegistrationId, request.Admin, cancellationToken);
}
