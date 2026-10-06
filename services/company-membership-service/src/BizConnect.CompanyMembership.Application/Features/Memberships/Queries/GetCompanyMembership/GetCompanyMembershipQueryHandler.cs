using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Memberships.Queries.GetCompanyMembership;

public sealed class GetCompanyMembershipQueryHandler(MembershipLifecycleService lifecycle) : IRequestHandler<GetCompanyMembershipQuery, Membership>
{
    public Task<Membership> Handle(GetCompanyMembershipQuery request, CancellationToken cancellationToken)
        => lifecycle.OwnerGetAsync(request.CompanyId, request.MembershipId, cancellationToken);
}
