using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.ListRequirements;

public sealed class ListRequirementsQueryHandler(MembershipCatalogService catalog) : IRequestHandler<ListRequirementsQuery, MembershipPage<MembershipRequirement>>
{
    public Task<MembershipPage<MembershipRequirement>> Handle(ListRequirementsQuery request, CancellationToken cancellationToken)
        => catalog.RequirementsAsync(request.TenantId, request.Status, request.PageNumber, request.PageSize, cancellationToken);
}
