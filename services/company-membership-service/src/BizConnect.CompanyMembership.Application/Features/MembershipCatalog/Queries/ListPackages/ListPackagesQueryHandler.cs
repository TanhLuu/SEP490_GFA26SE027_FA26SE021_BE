using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.ListPackages;

public sealed class ListPackagesQueryHandler(MembershipCatalogService catalog) : IRequestHandler<ListPackagesQuery, MembershipPage<MembershipPackage>>
{
    public Task<MembershipPage<MembershipPackage>> Handle(ListPackagesQuery request, CancellationToken cancellationToken)
        => catalog.PackagesAsync(request.TenantId, request.Status, request.PageNumber, request.PageSize, cancellationToken);
}
