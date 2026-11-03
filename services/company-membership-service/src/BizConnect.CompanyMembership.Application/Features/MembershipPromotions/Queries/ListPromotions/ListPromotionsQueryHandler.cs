using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Queries.ListPromotions;
public sealed class ListPromotionsQueryHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ICompanyQueryStore queries, MediatR.ISender mediator) : MembershipPromotionContext(store, actor, clock, queries, mediator), IRequestHandler<ListPromotionsQuery, IReadOnlyList<PromotionView>>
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
            var used = await RedemptionsAsync(row.PromotionId, ct);
            views.Add(new(row, PromotionRules.State(row, used, now), used));
        }

        return views;
    }
}
