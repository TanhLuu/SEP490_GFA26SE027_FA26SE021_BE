using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.OrganizationUnits.Queries.GetUnit;

public sealed class GetUnitQueryHandler(OrganizationUnitService units) : IRequestHandler<GetUnitQuery, OrganizationUnit>
{
    public Task<OrganizationUnit> Handle(GetUnitQuery request, CancellationToken cancellationToken)
        => units.GetUnitAsync(request.TenantId, request.UnitId, cancellationToken);
}
