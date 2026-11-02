using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.GetPackage;
public sealed class GetPackageQueryHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ITargetTenantValidation tenantValidation, MediatR.ISender promotions, IMembershipStore memberships, MediatR.ISender mediator, IPlatformMembershipQuota? platformQuota = null) : MembershipCatalogContext(store, actor, clock, tenantValidation, promotions, memberships, mediator, platformQuota), IRequestHandler<GetPackageQuery, MembershipPackage>
{
    public Task<MembershipPackage> Handle(GetPackageQuery request, CancellationToken cancellationToken)
    {
        var tenantId = request.TenantId;
        var id = request.PackageId;
        var ct = cancellationToken;
        return PackageAsync(tenantId, id, ct);
    }
}
