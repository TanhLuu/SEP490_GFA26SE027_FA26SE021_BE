using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.OrganizationUnits.Commands.SaveUnitType;

public sealed class SaveUnitTypeCommandHandler(OrganizationUnitService units) : IRequestHandler<SaveUnitTypeCommand, OrganizationUnitType>
{
    public Task<OrganizationUnitType> Handle(SaveUnitTypeCommand request, CancellationToken cancellationToken)
        => units.WriteTypeAsync(request.TenantId, request.UnitTypeId, request.Input, cancellationToken);
}
