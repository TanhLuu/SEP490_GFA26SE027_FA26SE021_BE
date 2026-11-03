using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.ListPackages;
public sealed class ListPackagesQueryHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ITargetTenantValidation tenantValidation, MediatR.ISender promotions, IMembershipStore memberships, MediatR.ISender mediator, IPlatformMembershipQuota? platformQuota = null) : MembershipCatalogContext(store, actor, clock, tenantValidation, promotions, memberships, mediator, platformQuota), IRequestHandler<ListPackagesQuery, MembershipPage<MembershipPackage>>
{
    public async Task<MembershipPage<MembershipPackage>> Handle(ListPackagesQuery request, CancellationToken cancellationToken)
    {
        var tenantId = request.TenantId;
        var status = request.Status;
        var page = request.PageNumber;
        var size = request.PageSize;
        var ct = cancellationToken;
        await actor.AssociationAsync(tenantId, ct);
        Rules.Page(page, size);
        Rules.Require(status is null || Enum.IsDefined(status.Value), 400, "INVALID_STATUS");
        var result = await memberships.PackagesAsync(tenantId, status, page, size, ct);
        await HydrateAsync(result.Items, ct);
        return result;
    }
}
