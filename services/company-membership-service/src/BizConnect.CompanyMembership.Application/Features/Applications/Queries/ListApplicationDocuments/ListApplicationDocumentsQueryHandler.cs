using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Applications.Queries.ListApplicationDocuments;

public sealed class ListApplicationDocumentsQueryHandler(MembershipApplicationService applications) : IRequestHandler<ListApplicationDocumentsQuery, IReadOnlyList<MembershipApplicationDocument>>
{
    public Task<IReadOnlyList<MembershipApplicationDocument>> Handle(ListApplicationDocumentsQuery request, CancellationToken cancellationToken)
        => applications.DocumentsAsync(request.ApplicationId, cancellationToken);
}
