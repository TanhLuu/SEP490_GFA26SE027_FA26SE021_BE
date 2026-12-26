using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
using BizConnect.CompanyMembership.Application.Features.Memberships;
using BizConnect.CompanyMembership.Application.Features.MembershipQuota;
namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.ListPackages;
public sealed class ListPackagesQueryHandler(MembershipCatalogActions actions, IBusinessActor actor, IMembershipStore memberships, IPlatformMembershipQuota? platformQuota = null) : IRequestHandler<ListPackagesQuery, MembershipPage<MembershipPackageView>>
{
    public async Task<MembershipPage<MembershipPackageView>> Handle(ListPackagesQuery request, CancellationToken cancellationToken)
    {
        var r = await HandleCoreAsync(request, cancellationToken);
        var assistantEnabled = await MembershipPackageView.AssistantEnabledAsync(platformQuota, request.TenantId, cancellationToken);
        return new(r.Items.Select(x => MembershipPackageView.From(x, assistantEnabled)).ToArray(), r.Page, r.PageSize, r.Total);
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
        Rules.Require(request.Search is null || request.Search.Length <= 255, 400, "INVALID_SEARCH");
        Rules.Require(status is null || Enum.IsDefined(status.Value), 400, "INVALID_STATUS");
        Rules.Require(request.BillingCycle is null or "YEARLY" or "MONTHLY", 400, "INVALID_BILLING_CYCLE");
        var result = await memberships.PackagesAsync(tenantId, status, page, size, ct, request.Search, request.BillingCycle);
        await actions.HydrateAsync(result.Items, ct);
        return result;
    }
}
