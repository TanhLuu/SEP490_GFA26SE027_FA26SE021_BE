using BizConnect.CompanyMembership.Application.Features.MembershipPromotions;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Rules;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
namespace BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Queries.ListPromotions;
public sealed class ListPromotionsQueryHandler(MembershipPromotionActions actions, ICompanyDataStore store, IBusinessActor actor, TimeProvider clock) : IRequestHandler<ListPromotionsQuery, MembershipPage<PromotionView>>
{
    public async Task<MembershipPage<PromotionView>> Handle(ListPromotionsQuery request, CancellationToken cancellationToken)
    {
        var (tenantId, packageId, ct) = (request.TenantId, request.PackageId, cancellationToken);
        Rules.Page(request.Page, request.PageSize);
        Rules.Require(request.Status is null or "CURRENT" or "ENDED", 400, "INVALID_STATUS");
        Rules.Require(request.Search is null || request.Search.Length <= 200, 400, "INVALID_SEARCH");
        await actor.AssociationAsync(tenantId, ct);
        var term = request.Search?.Trim().ToLowerInvariant() ?? "";
        var rows = await store.ListAsync<MembershipPackagePromotion>(x => x.TenantId == tenantId && (packageId == null || x.PackageId == packageId) && (term == "" || x.Name.ToLower().Contains(term)), ct);
        var now = clock.GetUtcNow();
        // Ended promotions pile up over the years; the list pages them, and usage is counted only for the page shown.
        var matching = rows.Where(x => request.Status switch
            {
                "CURRENT" => now < MembershipPackagePromotionRules.EffectiveEnd(x),
                "ENDED" => now >= MembershipPackagePromotionRules.EffectiveEnd(x),
                _ => true
            })
            .OrderByDescending(x => x.StartsAt).ThenBy(x => x.PromotionId).ToArray();
        var views = new List<PromotionView>();
        foreach (var row in matching.Skip((request.Page - 1) * request.PageSize).Take(request.PageSize))
        {
            var used = await actions.RedemptionsAsync(row.PromotionId, ct);
            views.Add(new(row, MembershipPackagePromotionRules.State(row, used, now), used));
        }

        return new(views, request.Page, request.PageSize, matching.Length);
    }
}
