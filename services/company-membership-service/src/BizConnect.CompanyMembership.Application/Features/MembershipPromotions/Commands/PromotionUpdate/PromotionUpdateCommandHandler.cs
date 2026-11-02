using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Commands.PromotionUpdate;
public sealed class PromotionUpdateCommandHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ICompanyQueryStore queries, MediatR.ISender mediator) : MembershipPromotionContext(store, actor, clock, queries, mediator), IRequestHandler<PromotionUpdateCommand, PromotionView>
{
    public Task<PromotionView> Handle(PromotionUpdateCommand request, CancellationToken ct)
    {
        var tenantId = request.tenantId;
        var id = request.id;
        var input = request.input;
        return store.SerializedAsync(tenantId, async () =>
        {
            var promotion = await PromotionAsync(tenantId, id, ct);
            var now = clock.GetUtcNow();
            Rules.Require(now < PromotionRules.EffectiveEnd(promotion), 409, "PROMOTION_ENDED");
            Rules.Require(input.PackageId == promotion.PackageId, 409, "PROMOTION_PACKAGE_IMMUTABLE");
            var used = await RedemptionsAsync(id, ct);
            var name = PromotionRules.Name(input.Name);
            if (promotion.StartsAt <= now)
            {
                // Purchases already made under these terms must stay comparable with later ones.
                Rules.Require(input.DiscountType == promotion.DiscountType && input.DiscountValue == promotion.DiscountValue && input.MaxDiscountAmount == promotion.MaxDiscountAmount && input.AppliesToNewPurchase == promotion.AppliesToNewPurchase && input.AppliesToRenewal == promotion.AppliesToRenewal && (input.StartsAt is null || input.StartsAt == promotion.StartsAt), 409, "PROMOTION_TERMS_LOCKED");
                Rules.Require(input.RedemptionLimit is null or (>= 1 and <= 1_000_000), 400, "INVALID_PROMOTION_LIMIT");
            }
            else
            {
                var package = await PackageAsync(tenantId, promotion.PackageId, ct);
                PromotionRules.Terms(input, package.Price ?? 0);
                promotion.StartsAt = input.StartsAt is { } start && start > now ? start : now;
                promotion.DiscountType = input.DiscountType!.Value;
                promotion.DiscountValue = input.DiscountValue;
                promotion.MaxDiscountAmount = input.MaxDiscountAmount;
                promotion.AppliesToNewPurchase = input.AppliesToNewPurchase;
                promotion.AppliesToRenewal = input.AppliesToRenewal;
            }

            Rules.Require(input.RedemptionLimit is null || input.RedemptionLimit >= used, 409, "PROMOTION_LIMIT_BELOW_REDEMPTIONS");
            PromotionRules.Period(promotion.StartsAt, input.EndsAt, now);
            await NoOverlapAsync(tenantId, promotion.PackageId, promotion.PromotionId, promotion.StartsAt, input.EndsAt, ct);
            promotion.Name = name;
            promotion.EndsAt = input.EndsAt;
            promotion.RedemptionLimit = input.RedemptionLimit;
            promotion.UpdatedAt = now;
            await store.SaveAsync(ct);
            return new PromotionView(promotion, PromotionRules.State(promotion, used, now), used);
        }, ct);
    }
}
