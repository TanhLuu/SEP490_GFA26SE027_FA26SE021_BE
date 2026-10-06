using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.OrganizationUnits.Queries.GetUnitType;

public sealed class GetUnitTypeQueryHandler(OrganizationUnitService units) : IRequestHandler<GetUnitTypeQuery, OrganizationUnitType>
{
    public Task<OrganizationUnitType> Handle(GetUnitTypeQuery request, CancellationToken cancellationToken)
        => units.GetTypeAsync(request.TenantId, request.UnitTypeId, cancellationToken);
}
