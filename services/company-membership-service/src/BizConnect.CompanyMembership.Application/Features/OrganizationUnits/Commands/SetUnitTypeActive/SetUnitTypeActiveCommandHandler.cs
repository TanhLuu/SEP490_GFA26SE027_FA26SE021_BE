using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.OrganizationUnits.Commands.SetUnitTypeActive;

public sealed class SetUnitTypeActiveCommandHandler(OrganizationUnitService units) : IRequestHandler<SetUnitTypeActiveCommand, OrganizationUnitType>
{
    public Task<OrganizationUnitType> Handle(SetUnitTypeActiveCommand request, CancellationToken cancellationToken)
        => units.TypeStateAsync(request.TenantId, request.UnitTypeId, request.Active, cancellationToken);
}
