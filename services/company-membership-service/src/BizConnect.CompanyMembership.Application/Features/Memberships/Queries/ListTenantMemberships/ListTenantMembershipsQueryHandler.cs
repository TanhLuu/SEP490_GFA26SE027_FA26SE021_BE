using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Memberships.Queries.ListTenantMemberships;

public sealed class ListTenantMembershipsQueryHandler(MembershipLifecycleService lifecycle) : IRequestHandler<ListTenantMembershipsQuery, MembershipPage<Membership>>
{
    public Task<MembershipPage<Membership>> Handle(ListTenantMembershipsQuery request, CancellationToken cancellationToken)
        => lifecycle.ListAsync(request.TenantId, request.Status, request.TagId, request.PageNumber, request.PageSize, cancellationToken);
}
