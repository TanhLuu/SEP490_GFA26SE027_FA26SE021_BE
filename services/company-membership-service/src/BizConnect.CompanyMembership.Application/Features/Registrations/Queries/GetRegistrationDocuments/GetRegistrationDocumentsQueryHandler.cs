using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Registrations.Queries.GetRegistrationDocuments;

public sealed class GetRegistrationDocumentsQueryHandler(RegistrationService registrations) : IRequestHandler<GetRegistrationDocumentsQuery, IReadOnlyList<BusinessRegistrationDocument>>
{
    public Task<IReadOnlyList<BusinessRegistrationDocument>> Handle(GetRegistrationDocumentsQuery request, CancellationToken cancellationToken)
        => registrations.DocumentsAsync(request.RegistrationId, request.Admin, cancellationToken);
}
