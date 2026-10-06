using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.ListTiers;

public sealed class ListTiersQueryHandler(MembershipCatalogService catalog) : IRequestHandler<ListTiersQuery, MembershipPage<MembershipTier>>
{
    public Task<MembershipPage<MembershipTier>> Handle(ListTiersQuery request, CancellationToken cancellationToken)
        => catalog.TiersAsync(request.TenantId, request.Status, request.PageNumber, request.PageSize, cancellationToken);
}
