using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Commands.PromotionHydrate;
public sealed class PromotionHydrateCommandHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ICompanyQueryStore queries, MediatR.ISender mediator) : MembershipPromotionContext(store, actor, clock, queries, mediator), IRequestHandler<PromotionHydrateCommand>
{
    public async Task Handle(PromotionHydrateCommand request, CancellationToken ct)
    {
        var packages = request.packages;
        if (packages.Count == 0)
            return;
        var now = clock.GetUtcNow();
        var ids = packages.Select(x => x.PackageId).ToArray();
        var running = await store.ListAsync<MembershipPackagePromotion>(x => ids.Contains(x.PackageId) && x.EndedAt == null && x.StartsAt <= now && now < x.EndsAt, ct);
        foreach (var package in packages)
        {
            var promotion = running.FirstOrDefault(x => x.PackageId == package.PackageId);
            if (promotion is null || package.Price is not { } price)
            {
                package.Promotion = null;
                continue;
            }

            var used = await RedemptionsAsync(promotion.PromotionId, ct);
            var remaining = promotion.RedemptionLimit is { } limit ? Math.Max(limit - used, 0) : (int? )null;
            if (remaining == 0)
            {
                package.Promotion = null;
                continue;
            }

            var discount = PromotionRules.Discount(promotion, price);
            package.Promotion = discount == 0 ? null : new PackagePromotionOffer(promotion.PromotionId, promotion.Name, promotion.DiscountType, promotion.DiscountValue, promotion.MaxDiscountAmount, promotion.EndsAt, remaining, promotion.AppliesToNewPurchase ? discount : null, promotion.AppliesToRenewal ? discount : null);
        }
    }
}
