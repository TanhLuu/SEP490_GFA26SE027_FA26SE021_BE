using BizConnect.CompanyMembership.Application.Business;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.OrganizationUnits.Queries.ListUnitParticipants;

public sealed class ListUnitParticipantsQueryHandler(OrganizationUnitService units) : IRequestHandler<ListUnitParticipantsQuery, MembershipPage<UnitParticipation>>
{
    public Task<MembershipPage<UnitParticipation>> Handle(ListUnitParticipantsQuery request, CancellationToken cancellationToken)
        => units.ParticipantsAsync(request.TenantId, request.UnitId, request.PageNumber, request.PageSize, cancellationToken);
}
