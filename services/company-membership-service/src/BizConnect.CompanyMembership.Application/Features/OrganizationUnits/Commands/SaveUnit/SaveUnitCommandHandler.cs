using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.OrganizationUnits.Commands.SaveUnit;

public sealed class SaveUnitCommandHandler(OrganizationUnitService units) : IRequestHandler<SaveUnitCommand, OrganizationUnit>
{
    public Task<OrganizationUnit> Handle(SaveUnitCommand request, CancellationToken cancellationToken)
        => units.WriteUnitAsync(request.TenantId, request.UnitId, request.Input, cancellationToken);
}
