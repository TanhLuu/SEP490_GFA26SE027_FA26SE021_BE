using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.ListTierBenefits;

public sealed class ListTierBenefitsQueryHandler(MembershipCatalogService catalog) : IRequestHandler<ListTierBenefitsQuery, IReadOnlyList<MembershipTierBenefit>>
{
    public Task<IReadOnlyList<MembershipTierBenefit>> Handle(ListTierBenefitsQuery request, CancellationToken cancellationToken)
        => catalog.BenefitsAsync(request.TenantId, request.TierId, cancellationToken);
}
