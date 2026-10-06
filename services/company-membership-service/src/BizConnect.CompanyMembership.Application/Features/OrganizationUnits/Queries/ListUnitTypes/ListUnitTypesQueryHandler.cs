using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.OrganizationUnits.Queries.ListUnitTypes;

public sealed class ListUnitTypesQueryHandler(OrganizationUnitService units) : IRequestHandler<ListUnitTypesQuery, MembershipPage<OrganizationUnitType>>
{
    public Task<MembershipPage<OrganizationUnitType>> Handle(ListUnitTypesQuery request, CancellationToken cancellationToken)
        => units.TypesAsync(request.TenantId, request.PageNumber, request.PageSize, cancellationToken);
}
