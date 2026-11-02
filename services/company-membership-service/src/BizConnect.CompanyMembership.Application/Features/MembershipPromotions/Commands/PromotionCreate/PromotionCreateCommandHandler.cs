using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Commands.PromotionCreate;
public sealed class PromotionCreateCommandHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ICompanyQueryStore queries, MediatR.ISender mediator) : MembershipPromotionContext(store, actor, clock, queries, mediator), IRequestHandler<PromotionCreateCommand, PromotionView>
{
    public Task<PromotionView> Handle(PromotionCreateCommand request, CancellationToken ct)
    {
        var tenantId = request.tenantId;
        var input = request.input;
        return store.SerializedAsync(tenantId, async () =>
        {
            await actor.AssociationAsync(tenantId, ct);
            var package = await PackageAsync(tenantId, input.PackageId, ct);
            var now = clock.GetUtcNow();
            var startsAt = input.StartsAt is { } start && start > now ? start : now;
            PromotionRules.Terms(input, package.Price ?? 0);
            PromotionRules.Period(startsAt, input.EndsAt, now);
            await NoOverlapAsync(tenantId, package.PackageId, null, startsAt, input.EndsAt, ct);
            var promotion = new MembershipPackagePromotion
            {
                PromotionId = Guid.NewGuid(),
                TenantId = tenantId,
                PackageId = package.PackageId,
                Name = PromotionRules.Name(input.Name),
                DiscountType = input.DiscountType!.Value,
                DiscountValue = input.DiscountValue,
                MaxDiscountAmount = input.MaxDiscountAmount,
                AppliesToNewPurchase = input.AppliesToNewPurchase,
                AppliesToRenewal = input.AppliesToRenewal,
                StartsAt = startsAt,
                EndsAt = input.EndsAt,
                RedemptionLimit = input.RedemptionLimit,
                CreatedByAccountId = actor.AccountId,
                CreatedAt = now,
                UpdatedAt = now
            };
            store.Add(promotion);
            await store.SaveAsync(ct);
            return new PromotionView(promotion, PromotionRules.State(promotion, 0, now), 0);
        }, ct);
    }
}
