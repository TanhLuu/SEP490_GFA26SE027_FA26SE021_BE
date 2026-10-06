using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.OrganizationUnits.Commands.SetUnitParticipation;

public sealed class SetUnitParticipationCommandHandler(OrganizationUnitService units) : IRequestHandler<SetUnitParticipationCommand, OrganizationUnitMembership>
{
    public Task<OrganizationUnitMembership> Handle(SetUnitParticipationCommand request, CancellationToken cancellationToken)
        => units.ParticipationAsync(request.TenantId, request.UnitId, request.MembershipId, request.Join, request.Input, cancellationToken);
}
