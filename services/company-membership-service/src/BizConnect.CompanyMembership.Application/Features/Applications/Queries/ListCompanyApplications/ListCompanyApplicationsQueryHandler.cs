using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Applications.Queries.ListCompanyApplications;

public sealed class ListCompanyApplicationsQueryHandler(MembershipApplicationService applications) : IRequestHandler<ListCompanyApplicationsQuery, MembershipPage<MembershipApplication>>
{
    public Task<MembershipPage<MembershipApplication>> Handle(ListCompanyApplicationsQuery request, CancellationToken cancellationToken)
        => applications.ListOwnedAsync(request.CompanyId, request.Status, request.PageNumber, request.PageSize, cancellationToken);
}
