using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.GetTier;

public sealed class GetTierQueryHandler(MembershipCatalogService catalog) : IRequestHandler<GetTierQuery, MembershipTier>
{
    public Task<MembershipTier> Handle(GetTierQuery request, CancellationToken cancellationToken)
        => catalog.GetTierAsync(request.TenantId, request.TierId, cancellationToken);
}
