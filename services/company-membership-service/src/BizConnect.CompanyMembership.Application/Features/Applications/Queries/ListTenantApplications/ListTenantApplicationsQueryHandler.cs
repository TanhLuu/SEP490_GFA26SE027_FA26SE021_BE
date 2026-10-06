using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Applications.Queries.ListTenantApplications;

public sealed class ListTenantApplicationsQueryHandler(MembershipApplicationService applications) : IRequestHandler<ListTenantApplicationsQuery, MembershipPage<MembershipApplication>>
{
    public Task<MembershipPage<MembershipApplication>> Handle(ListTenantApplicationsQuery request, CancellationToken cancellationToken)
        => applications.ListAsync(request.TenantId, request.Status, request.CompanyId, request.Search, request.PageNumber, request.PageSize, cancellationToken);
}
