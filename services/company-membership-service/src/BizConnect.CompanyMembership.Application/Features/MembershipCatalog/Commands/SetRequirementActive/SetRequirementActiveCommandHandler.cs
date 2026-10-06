using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Commands.SetRequirementActive;

public sealed class SetRequirementActiveCommandHandler(MembershipCatalogService catalog) : IRequestHandler<SetRequirementActiveCommand, MembershipRequirement>
{
    public Task<MembershipRequirement> Handle(SetRequirementActiveCommand request, CancellationToken cancellationToken)
        => catalog.SetRequirementActiveAsync(request.TenantId, request.RequirementId, request.Input, request.Active, cancellationToken);
}
