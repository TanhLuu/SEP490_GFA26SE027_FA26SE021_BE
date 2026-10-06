using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Commands.SaveRequirement;

public sealed class SaveRequirementCommandHandler(MembershipCatalogService catalog) : IRequestHandler<SaveRequirementCommand, MembershipRequirement>
{
    public Task<MembershipRequirement> Handle(SaveRequirementCommand request, CancellationToken cancellationToken)
        => catalog.WriteRequirementAsync(request.TenantId, request.RequirementId, request.Input, cancellationToken);
}
