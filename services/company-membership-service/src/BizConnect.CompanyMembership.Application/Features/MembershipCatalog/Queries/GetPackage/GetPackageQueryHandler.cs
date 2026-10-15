using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.GetPackage;

public sealed class GetPackageQueryHandler(MembershipCatalogService catalog) : IRequestHandler<GetPackageQuery, MembershipPackage>
{
    public Task<MembershipPackage> Handle(GetPackageQuery request, CancellationToken cancellationToken)
        => catalog.GetPackageAsync(request.TenantId, request.PackageId, cancellationToken);
}
