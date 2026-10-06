using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.OrganizationUnits.Commands.ChangeUnitStatus;

public sealed class ChangeUnitStatusCommandHandler(OrganizationUnitService units) : IRequestHandler<ChangeUnitStatusCommand, OrganizationUnit>
{
    public Task<OrganizationUnit> Handle(ChangeUnitStatusCommand request, CancellationToken cancellationToken)
        => units.UnitStateAsync(request.TenantId, request.UnitId, request.Target, cancellationToken);
}
