using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Memberships.Queries.GetTenantMembership;

public sealed class GetTenantMembershipQueryHandler(MembershipApprovalService approvals) : IRequestHandler<GetTenantMembershipQuery, Membership>
{
    public Task<Membership> Handle(GetTenantMembershipQuery request, CancellationToken cancellationToken)
        => approvals.GetAsync(request.TenantId, request.MembershipId, cancellationToken);
}
