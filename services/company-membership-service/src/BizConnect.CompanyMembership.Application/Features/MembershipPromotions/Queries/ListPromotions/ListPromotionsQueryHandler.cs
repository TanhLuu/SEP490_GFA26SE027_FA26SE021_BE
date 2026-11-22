using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipPromotions;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Rules;
namespace BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Queries.ListPromotions;
public sealed class ListPromotionsQueryHandler(MembershipPromotionActions actions, ICompanyDataStore store, IBusinessActor actor, TimeProvider clock) : IRequestHandler<ListPromotionsQuery, IReadOnlyList<PromotionView>>
{
    public async Task<IReadOnlyList<PromotionView>> Handle(ListPromotionsQuery request, CancellationToken cancellationToken)
    {
        var tenantId = request.TenantId;
        var packageId = request.PackageId;
        var ct = cancellationToken;
        await actor.AssociationAsync(tenantId, ct);
        var rows = await store.ListAsync<MembershipPackagePromotion>(x => x.TenantId == tenantId && (packageId == null || x.PackageId == packageId), ct);
        var now = clock.GetUtcNow();
        var views = new List<PromotionView>();
        foreach (var row in rows.OrderByDescending(x => x.StartsAt))
        {
            var used = await actions.RedemptionsAsync(row.PromotionId, ct);
            views.Add(new(row, MembershipPackagePromotionRules.State(row, used, now), used));
        }

        return views;
    }
}
