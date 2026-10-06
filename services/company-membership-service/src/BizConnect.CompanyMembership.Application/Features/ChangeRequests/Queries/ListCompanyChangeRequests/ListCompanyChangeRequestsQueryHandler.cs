using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.ChangeRequests.Queries.ListCompanyChangeRequests;

public sealed class ListCompanyChangeRequestsQueryHandler(MembershipLifecycleService lifecycle) : IRequestHandler<ListCompanyChangeRequestsQuery, MembershipPage<MembershipChangeRequest>>
{
    public Task<MembershipPage<MembershipChangeRequest>> Handle(ListCompanyChangeRequestsQuery request, CancellationToken cancellationToken)
        => lifecycle.OwnerChangesAsync(request.CompanyId, request.MembershipId, request.PageNumber, request.PageSize, cancellationToken);
}
