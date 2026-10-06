using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Memberships.Queries.ListCompanyMemberships;

public sealed class ListCompanyMembershipsQueryHandler(MembershipLifecycleService lifecycle) : IRequestHandler<ListCompanyMembershipsQuery, MembershipPage<Membership>>
{
    public Task<MembershipPage<Membership>> Handle(ListCompanyMembershipsQuery request, CancellationToken cancellationToken)
        => lifecycle.OwnerListAsync(request.CompanyId, request.PageNumber, request.PageSize, cancellationToken);
}
