using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Applications.Queries.ListInformationRequests;

public sealed class ListInformationRequestsQueryHandler(MembershipApplicationService applications) : IRequestHandler<ListInformationRequestsQuery, IReadOnlyList<MembershipInformationRequest>>
{
    public Task<IReadOnlyList<MembershipInformationRequest>> Handle(ListInformationRequestsQuery request, CancellationToken cancellationToken)
        => applications.RequestsAsync(request.ApplicationId, cancellationToken);
}
