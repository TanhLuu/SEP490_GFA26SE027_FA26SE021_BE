using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
using BizConnect.CompanyMembership.Application.Features.Memberships;
namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.ListPackages;
public sealed class ListPackagesQueryHandler(MembershipCatalogActions actions, IBusinessActor actor, IMembershipStore memberships) : IRequestHandler<ListPackagesQuery, MembershipPage<MembershipPackageView>>
{
    public async Task<MembershipPage<MembershipPackageView>> Handle(ListPackagesQuery request, CancellationToken cancellationToken)
    {
        var r = await HandleCoreAsync(request, cancellationToken);
        return new(r.Items.Select(MembershipPackageView.From).ToArray(), r.Page, r.PageSize, r.Total);
    }

    private async Task<MembershipPage<MembershipPackage>> HandleCoreAsync(ListPackagesQuery request, CancellationToken cancellationToken)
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
        await actions.HydrateAsync(result.Items, ct);
        return result;
    }
}
