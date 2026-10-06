using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.ChangeRequests.Queries.ListTenantChangeRequests;

public sealed class ListTenantChangeRequestsQueryHandler(MembershipLifecycleService lifecycle) : IRequestHandler<ListTenantChangeRequestsQuery, MembershipPage<MembershipChangeRequest>>
{
    public Task<MembershipPage<MembershipChangeRequest>> Handle(ListTenantChangeRequestsQuery request, CancellationToken cancellationToken)
        => lifecycle.ChangesAsync(request.TenantId, request.MembershipId, request.PageNumber, request.PageSize, cancellationToken);
}
