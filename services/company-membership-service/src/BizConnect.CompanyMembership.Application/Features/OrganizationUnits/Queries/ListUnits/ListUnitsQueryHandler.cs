using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.OrganizationUnits.Queries.ListUnits;

public sealed class ListUnitsQueryHandler(OrganizationUnitService units) : IRequestHandler<ListUnitsQuery, MembershipPage<OrganizationUnit>>
{
    public Task<MembershipPage<OrganizationUnit>> Handle(ListUnitsQuery request, CancellationToken cancellationToken)
        => units.UnitsAsync(request.TenantId, request.PageNumber, request.PageSize, cancellationToken);
}
