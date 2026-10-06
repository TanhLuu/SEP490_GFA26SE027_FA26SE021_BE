using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.GetRequirement;

public sealed class GetRequirementQueryHandler(MembershipCatalogService catalog) : IRequestHandler<GetRequirementQuery, MembershipRequirement>
{
    public Task<MembershipRequirement> Handle(GetRequirementQuery request, CancellationToken cancellationToken)
        => catalog.GetRequirementAsync(request.TenantId, request.RequirementId, cancellationToken);
}
